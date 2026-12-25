// The browser features that C# cannot reach by itself. Game rules do not belong here.
window.partyGameHelper = {
    load: key => localStorage.getItem(key),
    save: (key, value) => localStorage.setItem(key, value),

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
        // Unfinished words show that someone has gone on talking. An endless session reports the start of speech only once.
        ears.interimResults = ears.continuous;
        ears.onspeechstart = () => { if (this.ears === ears) page.invokeMethodAsync('SpeechStarted'); };
        ears.onresult = e => {
            failures = 0;
            // Checked once, because the reply to the first sentence closes the microphone before the next one is handed over.
            if (this.ears !== ears) return;
            for (let i = e.resultIndex; i < e.results.length; i++)
                if (e.results[i].isFinal)
                    page.invokeMethodAsync('Heard', Array.from(e.results[i], guess => guess.transcript));
                else
                    page.invokeMethodAsync('SpeechStarted');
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
    // Until then it reports what it has understood so far.
    dictate(page) {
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
                if (!finished)
                    page.invokeMethodAsync('DictatedSoFar', [...said.map(part => part[0]), unsure].join(' ').trim());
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

    // A step back in the browser closes a dialog, or goes one step back in the app. The browser keeps one extra step in
    // its history for that while there is somewhere to go back to.
    onBack(page) {
        addEventListener('popstate', async () => {
            if (this.leaving) {
                this.leaving = false;
                return this.guardBack(this.wantGuard);
            }
            if (!this.guarded) return;
            this.guarded = false;
            this.closeSheet() || await page.invokeMethodAsync('GoBack');
            this.guardBack(this.wantGuard);
        });
    },
    guardBack(on) {
        this.wantGuard = on;
        if (on === !!this.guarded || this.leaving) return;
        this.guarded = on;
        if (on) history.pushState(null, '');
        else {
            this.leaving = true;
            history.back();
        }
    },
    // Closes the dialog on top, as a tap outside it does. Returns false when there is none.
    closeSheet() {
        const sheet = [...document.querySelectorAll('.sheet-back, .entry-close')].pop();
        sheet?.click();
        return !!sheet;
    },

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

// iPhones only allow sound that starts from a tap, so the first tap unlocks it. A finger going down isn't a tap yet.
addEventListener('click', () => {
    try { partyVoice.unlock(); } catch { }
    if ('speechSynthesis' in window) speechSynthesis.speak(new SpeechSynthesisUtterance(''));
}, { once: true, capture: true });
