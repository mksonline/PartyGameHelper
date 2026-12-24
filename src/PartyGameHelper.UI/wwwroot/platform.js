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
            setTimeout(done, 8000); // Some browsers never report the end.
            speechSynthesis.speak(speech);
        });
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
