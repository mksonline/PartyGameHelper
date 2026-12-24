// Shows what the server draws. Kept small and plain for old TV browsers.
(function () {
    var board = document.getElementById('board');
    var waiting = document.getElementById('waiting');
    var lost = document.getElementById('lost');
    var sound = document.getElementById('sound');
    var code = document.body.getAttribute('data-code');
    var events;

    function follow(withSound) {
        if (events) events.close();
        events = new EventSource('/tv/' + code + '/events' + (withSound ? '?sound=true' : ''));
        events.onopen = function () { lost.hidden = true; };
        events.onerror = function () {
            lost.hidden = false;
            // The server no longer knows this code, so ask for a new one.
            if (events.readyState === 2) setTimeout(function () { location.href = '/tv'; }, 3000);
        };
        events.addEventListener('board', function (e) {
            var update = JSON.parse(e.data);
            board.innerHTML = update.html;
            waiting.hidden = !!update.html;
            if (withSound && update.words) speak(update.words);
        });
    }

    function speak(words) {
        var speech = new SpeechSynthesisUtterance(words);
        speech.lang = 'en-IN';
        speech.rate = 0.9;
        speechSynthesis.cancel();
        speechSynthesis.speak(speech);
    }

    // Browsers stay silent until someone presses a button on the page.
    if ('speechSynthesis' in window) {
        sound.onclick = function () {
            sound.hidden = true;
            speak('Sound is on');
            follow(true);
        };
    } else {
        sound.hidden = true;
    }

    if (navigator.wakeLock) navigator.wakeLock.request('screen').catch(function () { });
    follow(false);
})();
