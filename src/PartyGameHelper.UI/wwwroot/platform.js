// The browser features that C# cannot reach by itself. Game rules do not belong here.
window.partyGameHelper = {
    load: key => localStorage.getItem(key),
    save: (key, value) => localStorage.setItem(key, value),

    speak(words) {
        return new Promise(done => {
            if (!('speechSynthesis' in window)) return done();
            speechSynthesis.cancel();
            const speech = new SpeechSynthesisUtterance(words);
            speech.lang = 'en-IN';
            speech.rate = 0.9;
            speech.onend = speech.onerror = () => done();
            setTimeout(done, 8000 + words.length * 250); // Some browsers never report the end.
            speechSynthesis.speak(speech);
        });
    },

    // Speech recognition ends by itself after each pause, so it is started again until told to stop.
    listen(page) {
        this.stopListening();
        const Recognition = window.SpeechRecognition || window.webkitSpeechRecognition;
        const stop = problem => {
            this.stopListening();
            page.invokeMethodAsync('Stopped', problem);
        };
        if (!Recognition) return void stop('NotSupported');

        const ears = new Recognition();
        let failures = 0, timer;
        const start = () => {
            if (this.ears !== ears || document.hidden) return;
            try { ears.start(); } catch { } // Already started.
        };
        const again = () => {
            clearTimeout(timer);
            timer = setTimeout(start, 250 * 2 ** failures);
        };
        ears.lang = 'en-IN';
        ears.maxAlternatives = 5;
        // Phones handle one sentence at a time more reliably than an endless one.
        ears.continuous = !matchMedia('(pointer: coarse)').matches;
        ears.onspeechstart = () => { if (this.ears === ears) page.invokeMethodAsync('SpeechStarted'); };
        ears.onresult = e => {
            failures = 0;
            for (let i = e.resultIndex; i < e.results.length; i++)
                if (e.results[i].isFinal && this.ears === ears)
                    page.invokeMethodAsync('Heard', Array.from(e.results[i], guess => guess.transcript));
        };
        ears.onerror = e => {
            if (this.ears !== ears) return;
            if (e.error === 'not-allowed' || e.error === 'service-not-allowed' || e.error === 'audio-capture')
                stop(isSecureContext ? 'NotAllowed' : 'NotSecure');
            else if (e.error === 'language-not-supported') stop('NotSupported');
            else if (e.error === 'network' && ++failures > 3) stop('NoService');
        };
        ears.onend = again;
        document.addEventListener('visibilitychange', again);

        this.ears = ears;
        this.closeEars = () => {
            clearTimeout(timer);
            document.removeEventListener('visibilitychange', again);
            try { ears.abort(); } catch { }
        };
        start();
    },
    stopListening() {
        const close = this.closeEars;
        this.ears = this.closeEars = null;
        close?.();
    },

    canFullScreen: () => !!document.fullscreenEnabled,
    isFullScreen: () => !!document.fullscreenElement,
    toggleFullScreen: () => (document.fullscreenElement
        ? document.exitFullscreen()
        : document.documentElement.requestFullscreen()).catch(() => { }),
    onFullScreenChange: page => document.addEventListener('fullscreenchange',
        () => page.invokeMethodAsync('FullScreenChanged', !!document.fullscreenElement)),

    // Browsers let go of the screen when the app is hidden, so take hold again when it returns.
    async keepAwake(on) {
        this.wantAwake = on;
        try {
            if (on && navigator.wakeLock && document.visibilityState === 'visible')
                this.lock = await navigator.wakeLock.request('screen');
            else if (!on) await this.lock?.release();
        } catch { }
    }
};

document.addEventListener('visibilitychange', () => {
    if (partyGameHelper.wantAwake) partyGameHelper.keepAwake(true);
});

// iPhones only allow speech that starts from a tap, so the first tap unlocks it.
addEventListener('pointerdown', () => {
    if ('speechSynthesis' in window) speechSynthesis.speak(new SpeechSynthesisUtterance(''));
}, { once: true });
