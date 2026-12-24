// Shows what the server draws, and sends button presses to the phone. Kept small and plain for old TV browsers.
(function () {
    var REST = 700; // Swallows a nervous double press, as on the phone.
    var ARROWS = { 37: [-1, 0], 38: [0, -1], 39: [1, 0], 40: [0, 1] };

    var code = document.body.getAttribute('data-code');
    var sound = byId('sound');
    var events, beforeAsking, lastPress = 0, serverLost = false, phoneTimer;

    function byId(id) { return document.getElementById(id); }
    function each(list, act) { for (var i = 0; i < list.length; i++) act(list[i]); }

    function follow(withSound) {
        if (events) events.close();
        events = new EventSource('/tv/' + code + '/events' + (withSound ? '?sound=true' : ''));
        events.onopen = function () { serverLost = false; tell(''); };
        events.onerror = function () {
            serverLost = true;
            tell('Lost the game server. Trying again.');
            // The server no longer knows this code, so ask for a new one.
            if (events.readyState === 2) setTimeout(function () { location.href = '/tv'; }, 3000);
        };
        events.addEventListener('board', function (e) {
            var update = JSON.parse(e.data);
            tell(''); // The phone has answered.
            show(update);
            if (withSound && update.words) speak(update.words, update.playful);
        });
    }

    function show(update) {
        var playing = !!update.html;
        byId('board').innerHTML = update.html;
        byId('waiting').hidden = true;
        byId('keys').hidden = !playing;
        byId('home').hidden = playing;
        each(document.querySelectorAll('[data-game]'), function (part) {
            part.hidden = part.getAttribute('data-game') !== update.game;
        });
        each(document.querySelectorAll('[data-not-game]'), function (part) {
            part.hidden = part.getAttribute('data-not-game') === update.game;
        });
        byId('winners-key').hidden = !update.wins;
        if (!playing || !update.wins) byId('winners').hidden = true;

        var wasAsking = !byId('ask').hidden;
        if (update.question && !wasAsking) beforeAsking = document.activeElement;
        byId('ask-words').textContent = update.question || '';
        byId('ask').hidden = !update.question;

        var wins = byId('wins'), scrolled = wins.scrollTop, won = update.wins || [];
        wins.innerHTML = '';
        // The newest first, because that is the one people look for.
        each(won.slice().reverse(), function (win) {
            wins.appendChild(document.createElement('li')).textContent = win;
        });
        byId('no-wins').hidden = won.length > 0;
        wins.scrollTop = scrolled;
        countHiddenWins();

        each(document.querySelectorAll('[data-command]'), function (key) {
            key.disabled = update.commands.indexOf(key.getAttribute('data-command')) < 0;
        });
        // Back to the button that led to the question, if it can still be pressed.
        if (wasAsking && !update.question && reachable().indexOf(beforeAsking) >= 0) beforeAsking.focus();
        keepFocus();
    }

    // Moves by whole lines, so that no name is cut in half at the top.
    function scrollWins(down) {
        var wins = byId('wins'), top = wins.scrollTop, page = wins.clientHeight * 0.8, line = 0;
        each(wins.children, function (win) {
            var at = win.offsetTop - wins.children[0].offsetTop;
            if (at <= Math.max(0, top + (down ? page : -page))) line = at;
        });
        wins.scrollTop = line;
        countHiddenWins();
    }

    function countHiddenWins() {
        var wins = byId('wins'), box = wins.getBoundingClientRect(), above = 0, below = 0;
        if (!box.height) return;
        each(wins.children, function (win) {
            var at = win.getBoundingClientRect();
            if (at.top < box.top - 2) above++;
            else if (at.bottom > box.bottom + 2) below++;
        });
        var words = [];
        if (above) words.push('\u25B2 ' + above + ' more above');
        if (below) words.push('\u25BC ' + below + ' more below');
        byId('more-wins').textContent = words.join('   ');
        byId('more-wins').hidden = !words.length;
    }

    // Only the top window's buttons can be reached.
    function reachable() {
        var top = !byId('ask').hidden ? byId('ask') : !byId('winners').hidden ? byId('winners') : document;
        return Array.prototype.filter.call(top.querySelectorAll('button'), function (key) {
            return !key.disabled && key.offsetWidth > 0;
        });
    }

    // A remote needs a focused button to start from. Disabling or hiding a button drops its focus.
    function keepFocus() {
        var keys = reachable();
        if (keys.length && keys.indexOf(document.activeElement) < 0) keys[0].focus();
    }

    function move(x, y) {
        var from = document.activeElement.getBoundingClientRect(), best, bestCost = Infinity;
        each(reachable(), function (key) {
            if (key === document.activeElement) return;
            var to = key.getBoundingClientRect();
            // The gap in the arrow's direction, then how far off to the side the button is.
            var ahead = x ? (x > 0 ? to.left - from.right : from.left - to.right) : (y > 0 ? to.top - from.bottom : from.top - to.bottom);
            var aside = x ? Math.max(0, to.top - from.bottom, from.top - to.bottom) : Math.max(0, to.left - from.right, from.left - to.right);
            var cost = ahead + aside * 3;
            if (ahead >= -2 && cost < bestCost) { best = key; bestCost = cost; }
        });
        if (best) best.focus();
    }

    function press(command) {
        var now = Date.now();
        if (now - lastPress < REST) return;
        lastPress = now;

        var request = new XMLHttpRequest();
        request.open('POST', '/api/screens/' + code + '/commands/' + command);
        request.onload = function () {
            if (request.status === 409) tellForNow('Your phone isn\'t answering. Open the game on it.');
        };
        request.onerror = function () { tellForNow('Lost the game server. Trying again.'); };
        request.send();
    }

    function tell(words) {
        byId('lost').textContent = words;
        byId('lost').hidden = !words;
    }

    function tellForNow(words) {
        tell(words);
        clearTimeout(phoneTimer);
        phoneTimer = setTimeout(function () { if (!serverLost) tell(''); }, 6000);
    }

    function speak(words, playful) {
        var speech = new SpeechSynthesisUtterance(words);
        speech.lang = 'en-IN';
        speech.rate = playful ? 0.95 : 0.9;
        speech.pitch = playful ? 1.5 : 1;
        speechSynthesis.cancel();
        speechSynthesis.speak(speech);
    }

    document.addEventListener('click', function (e) {
        var key = e.target;
        while (key && key.tagName !== 'BUTTON') key = key.parentElement;
        if (!key) return;

        var opens = key.getAttribute('data-opens'), closes = key.getAttribute('data-closes');
        if (key.getAttribute('data-command')) press(key.getAttribute('data-command'));
        if (opens) { byId(opens).hidden = false; byId('wins').scrollTop = 0; countHiddenWins(); keepFocus(); }
        if (closes) {
            byId(closes).hidden = true;
            document.querySelector('[data-opens="' + closes + '"]').focus();
        }
    });

    document.addEventListener('keydown', function (e) {
        var arrow = ARROWS[e.keyCode];
        if (!arrow) return;
        e.preventDefault();
        // The winners window has a single button, so up and down are free to scroll the list.
        if (arrow[1] && byId('ask').hidden && !byId('winners').hidden) scrollWins(arrow[1] > 0);
        else move(arrow[0], arrow[1]);
    });

    // Browsers stay silent until someone presses a button on the page.
    if ('speechSynthesis' in window) {
        sound.onclick = function () {
            sound.hidden = true;
            speak('Sound is on');
            follow(true);
            keepFocus();
        };
    } else {
        sound.hidden = true;
    }

    if (navigator.wakeLock) navigator.wakeLock.request('screen').catch(function () { });
    follow(false);
})();
