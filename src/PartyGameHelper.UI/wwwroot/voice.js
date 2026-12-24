// Speaks, and makes the cartoon sounds. Every sound is made up here from plain tones, so there are no recordings.
// The phone and the TV both use it. Kept small and plain for old TV browsers.
window.partyVoice = (function () {
    var context, output, turn = 0, finish = null, silent = false;

    // Each sound returns how long it lasts, in seconds. "p" is how high the character's voice is, with 1 in the middle.
    var SOUNDS = {
        'pop': function (at) {
            tone(at, 0.09, 'sine', [300, 900], 0.5);
            return 0.12;
        },
        'boing': function (at, p) {
            wobble(tone(at, 0.55, 'triangle', [170 * p, 300 * p, 190 * p], 0.6), at, 0.55, 22, 70 * p);
            return 0.5;
        },
        'slide-up': function (at, p) {
            tone(at, 0.4, 'sine', [320 * p, 1500 * p], 0.45);
            tone(at + 0.4, 0.08, 'square', [1200, 1700], 0.15);
            return cry(at + 0.1, p, [1, 1.7], 0.35);
        },
        'slide-down': function (at, p) {
            tone(at, 0.5, 'sine', [1300 * p, 180 * p], 0.45);
            crash(at + 0.48, 0.3, 700);
            return 0.7;
        },
        'zoom': function (at, p) {
            tone(at, 0.45, 'sawtooth', [120 * p, 900 * p, 1800 * p], 0.15);
            crash(at + 0.05, 0.4, 2500);
            return 0.45;
        },
        'rev': function (at) {
            wobble(tone(at, 0.28, 'sawtooth', [60, 130, 80], 0.6), at, 0.28, 30, 18);
            wobble(tone(at + 0.3, 0.5, 'sawtooth', [70, 300], 0.6), at + 0.3, 0.5, 34, 22);
            return 0.8;
        },
        'rewind': function (at) {
            for (var i = 0; i < 6; i++) tone(at + i * 0.07, 0.06, 'square', [1100 - i * 130, 700 - i * 90], 0.35);
            return 0.45;
        },
        'twinkle': function (at, p) {
            notes(at, 0.08, 'sine', [784, 988, 1175, 1568, 1976], 0.35);
            return cry(at + 0.3, p, [1.2, 1.5, 1.2], 0.35);
        },
        'sad': function (at, p) {
            for (var i = 0; i < 3; i++) {
                var lasts = i === 2 ? 0.55 : 0.24, from = 330 * Math.pow(0.89, i);
                wobble(tone(at + i * 0.27, lasts, 'sawtooth', [from, from * 0.94], 0.2, 900), at + i * 0.27, lasts, 6, 9);
            }
            return cry(at + 0.75, p, [1.3, 1, 0.7], 0.45);
        },
        'cheer': function (at, p) {
            notes(at, 0.1, 'square', [523, 659, 784, 1047], 0.13);
            tone(at + 0.4, 0.45, 'square', [1047, 1047], 0.13);
            crash(at + 0.4, 0.5, 5000);
            return cry(at + 0.4, p, [1, 1.8, 1.5], 0.5);
        },
        'drum-roll': function (at) {
            for (var i = 0; i < 16; i++) crash(at + i * 0.045, 0.05, 260 + i * 12);
            crash(at + 0.75, 0.35, 6000);
            return 0.95;
        }
    };

    function glide(value, steps, at, lasts) {
        value.setValueAtTime(steps[0], at);
        for (var i = 1; i < steps.length; i++) value.linearRampToValueAtTime(steps[i], at + lasts * i / (steps.length - 1));
    }

    // Fades in and out, because a sound that starts or stops at once clicks.
    function envelope(at, lasts, loud) {
        var gain = context.createGain();
        gain.gain.setValueAtTime(0, at);
        gain.gain.linearRampToValueAtTime(loud, at + Math.min(0.02, lasts / 4));
        gain.gain.setValueAtTime(loud, at + lasts * 0.6);
        gain.gain.linearRampToValueAtTime(0, at + lasts);
        gain.connect(output);
        return gain;
    }

    function tone(at, lasts, shape, pitches, loud, dull) {
        var voice = context.createOscillator(), to = envelope(at, lasts, loud);
        voice.type = shape;
        glide(voice.frequency, pitches, at, lasts);
        if (dull) {
            var filter = context.createBiquadFilter();
            filter.frequency.value = dull;
            filter.connect(to);
            to = filter;
        }
        voice.connect(to);
        voice.start(at);
        voice.stop(at + lasts);
        return voice;
    }

    function notes(at, each, shape, pitches, loud) {
        for (var i = 0; i < pitches.length; i++) tone(at + i * each, each * 1.3, shape, [pitches[i], pitches[i]], loud);
    }

    function wobble(voice, at, lasts, speed, depth) {
        var shaker = context.createOscillator(), much = context.createGain();
        shaker.frequency.value = speed;
        much.gain.value = depth;
        shaker.connect(much);
        much.connect(voice.frequency);
        shaker.start(at);
        shaker.stop(at + lasts);
    }

    // Noise around one pitch: low for a thump, high for a hiss.
    function crash(at, lasts, pitch) {
        var length = Math.ceil(context.sampleRate * lasts), buffer = context.createBuffer(1, length, context.sampleRate);
        var samples = buffer.getChannelData(0), noise = context.createBufferSource(), filter = context.createBiquadFilter();
        for (var i = 0; i < length; i++) samples[i] = (Math.random() * 2 - 1) * (1 - i / length);
        noise.buffer = buffer;
        filter.type = 'bandpass';
        filter.frequency.value = pitch;
        noise.connect(filter);
        filter.connect(envelope(at, lasts, 0.7));
        noise.start(at);
    }

    // The character's own little cry: a buzz through a mouth that opens and closes. It returns when the cry ends.
    function cry(at, p, tune, lasts) {
        var throat = context.createOscillator(), mouth = context.createBiquadFilter();
        throat.type = 'sawtooth';
        glide(throat.frequency, tune.map(function (step) { return 230 * p * step; }), at, lasts);
        mouth.type = 'bandpass';
        mouth.Q.value = 4;
        glide(mouth.frequency, [350 + 200 * p, 900 + 700 * p, 400 + 200 * p], at, lasts);
        throat.connect(mouth);
        mouth.connect(envelope(at, lasts, 0.9));
        throat.start(at);
        throat.stop(at + lasts);
        return at + lasts - context.currentTime;
    }

    // Browsers stay silent until this runs in a tap. An iPhone also interrupts the sound, for example for a call.
    function unlock() {
        var Context = window.AudioContext || window.webkitAudioContext;
        if (!context && Context) context = new Context();
        if (context && context.state !== 'running') context.resume();
    }

    // Returns how long the sound takes, in milliseconds.
    function play(reaction) {
        if (!SOUNDS[reaction.sound]) return 0;
        try {
            unlock();
            if (!context) return 0;
            output = context.createGain();
            output.gain.value = 0.35;
            output.connect(context.destination);
            return SOUNDS[reaction.sound](context.currentTime + 0.02, 0.5 + reaction.pitch / 2) * 1000 + 40;
        } catch (e) {
            return 0; // The words matter more than the sound.
        }
    }

    function utter(words, pitch, rate, mine, done) {
        if (mine !== turn) return;
        if (!words) return done();
        if (!('speechSynthesis' in window)) return done(false);
        var speech = new SpeechSynthesisUtterance(words), started = false, ended = false;
        function end() {
            if (ended) return;
            ended = true;
            if (mine === turn) silent = !started;
            done(started);
        }
        speech.onstart = function () { started = true; silent = false; };
        speech.lang = 'en-IN';
        speech.pitch = pitch;
        speech.rate = rate;
        speech.onend = speech.onerror = end;
        setTimeout(end, 8000 + words.length * 250); // Some browsers never report the end.
        // A muted tab or a voice that is stuck never starts. Waiting for its end would keep the microphone closed.
        setTimeout(function () { if (!started) end(); }, silent ? 1500 : 4000);
        speechSynthesis.speak(speech);
    }

    // Cuts off whatever is playing or being said, and tells whoever was waiting for it.
    function hush() {
        turn++;
        if (output) { output.disconnect(); output = null; }
        if ('speechSynthesis' in window) speechSynthesis.cancel();
        var waiting = finish;
        finish = null;
        if (waiting) waiting(null);
    }

    function begin(act) {
        hush();
        var mine = turn;
        function done(spoke) {
            if (mine !== turn) return;
            var waiting = finish;
            finish = null;
            if (waiting) waiting(spoke);
        }
        var promise = window.Promise && new Promise(function (resolve) { finish = resolve; });
        act(mine, done);
        return promise;
    }

    return {
        hush: hush,
        unlock: unlock,

        // Resolves with true, with false when the browser made no sound, or with null when newer words cut these off.
        // The sound, then the short word in the character's voice, then the words themselves in the normal voice.
        speak: function (words, reaction) {
            return begin(function (mine, done) {
                function plain() { utter(words, 1, 0.9, mine, done); }
                if (!reaction) return plain();
                setTimeout(function () { utter(reaction.words, reaction.pitch, reaction.rate, mine, plain); }, play(reaction));
            });
        },

        // Only the sound, for an app that speaks with the device's own voice.
        sound: function (reaction) {
            return begin(function (mine, done) { setTimeout(function () { done(true); }, play(reaction)); });
        }
    };
})();
