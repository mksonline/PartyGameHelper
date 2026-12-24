// The browser features that C# cannot reach by itself. Game rules do not belong here.
window.partyGameHelper = {
    load: key => localStorage.getItem(key),
    save: (key, value) => localStorage.setItem(key, value),

    speak(words, playful) {
        return new Promise(done => {
            if (!('speechSynthesis' in window)) return done();
            speechSynthesis.cancel();
            const speech = new SpeechSynthesisUtterance(words);
            speech.lang = 'en-IN';
            speech.rate = playful ? 0.95 : 0.9;
            speech.pitch = playful ? 1.5 : 1;
            speech.onend = speech.onerror = () => done();
            setTimeout(done, 8000 + words.length * 250); // Some browsers never report the end.
            speechSynthesis.speak(speech);
        });
    },

    hush() {
        if ('speechSynthesis' in window) speechSynthesis.cancel();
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

    // Takes down what is said while a button is held. Resolves with the words after finishDictating.
    dictate() {
        this.stopListening();
        const Recognition = window.SpeechRecognition || window.webkitSpeechRecognition;
        if (!Recognition) return Promise.resolve({ guesses: [], problem: 'NotSupported' });

        return new Promise(done => {
            const ears = new Recognition();
            const said = [];
            let unsure = '', running = false, released = false, finished = false, timer;
            const keep = () => {
                if (unsure) said.push([unsure]);
                unsure = '';
            };
            const finish = problem => {
                if (finished) return;
                finished = true;
                clearTimeout(timer);
                this.release = null;
                keep();
                try { ears.abort(); } catch { }
                // The other guesses only help when everything was said in one go.
                const guesses = said.length > 1 ? [said.map(part => part[0]).join(' ')] : said[0] ?? [];
                done({ guesses, problem: problem ?? null });
            };
            const start = () => {
                running = true;
                try { ears.start(); } catch { running = false; timer = setTimeout(start, 200); }
            };

            ears.lang = 'en-IN';
            ears.maxAlternatives = 5;
            ears.interimResults = true;
            ears.continuous = !matchMedia('(pointer: coarse)').matches;
            ears.onresult = e => {
                unsure = '';
                for (let i = e.resultIndex; i < e.results.length; i++) {
                    const guesses = Array.from(e.results[i], guess => guess.transcript.trim());
                    if (e.results[i].isFinal) said.push(guesses);
                    else unsure = `${unsure} ${guesses[0]}`.trim();
                }
            };
            ears.onerror = e => {
                if (e.error === 'not-allowed' || e.error === 'service-not-allowed' || e.error === 'audio-capture')
                    finish(isSecureContext ? 'NotAllowed' : 'NotSecure');
                else if (e.error === 'language-not-supported') finish('NotSupported');
                else if (e.error === 'network') finish('NoService');
            };
            // It also ends at a pause, so carry on until the button is let go.
            ears.onend = () => {
                running = false;
                if (released) return finish();
                keep();
                if (!finished) timer = setTimeout(start, 100);
            };
            this.release = () => {
                released = true;
                clearTimeout(timer);
                if (!running) return finish();
                ears.stop();
                timer = setTimeout(finish, 3000); // Some browsers never report the end.
            };
            start();
        });
    },
    // Blazor remembers the function it finds here, so it has to stay the same one.
    finishDictating() { this.release?.(); },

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

// A held button hears the release even if the finger or mouse has slid off it.
addEventListener('pointerdown', e => {
    e.target.closest?.('[data-hold]')?.setPointerCapture(e.pointerId);
});

// iPhones only allow speech that starts from a tap, so the first tap unlocks it.
addEventListener('pointerdown', () => {
    if ('speechSynthesis' in window) speechSynthesis.speak(new SpeechSynthesisUtterance(''));
}, { once: true });
