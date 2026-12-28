/*
The MIT License (MIT)

Copyright (c) 2014-2023 Ichiro Maruta

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
*/

$(function () {
	var Core = window.TimeKeeperCore;
	var nletters = 5;
	var last_nletters = 5;
	var currentTheme = 'default';
	var hasReceivedState = false;
	var broadcastChannel = null;

	function resize_display() {
		var height = $('body').height();
		var width = $('body').width();
		var theight = Math.min(height * 3 / 5, width * 1.95 / nletters);
		$('#time').css('top', (height - theight) / 2);
		$('#time').css('font-size', theight + 'px');
		$('#time').css('line-height', theight + 'px');
		var sheight = theight / 6;
		$('#state').css('top', height / 2 - theight / 2 - sheight / 2);
		$('#state').css('font-size', sheight + 'px');
		$('#state').css('line-height', sheight + 'px');
		var iheight = sheight;
		$('#info').css('top', height / 2 + theight / 2);
		$('#info').css('font-size', iheight + 'px');
		$('#info').css('line-height', iheight + 'px');
	}

	function applyState(payload) {
		if (!payload || payload.source !== 'timekeeper-controller' || payload.type !== 'state') {
			return;
		}
		hasReceivedState = true;

		var timeStr = typeof payload.timeStr === 'string' ? payload.timeStr : '00:00';
		nletters = Math.max(5, timeStr.length);
		$('#time').text(timeStr);
		if (nletters !== last_nletters) {
			last_nletters = nletters;
			resize_display();
		}

		$('#state').text(typeof payload.stateText === 'string' ? payload.stateText : '');
		$('#info').html(DOMPurify.sanitize(typeof payload.infoHtml === 'string' ? payload.infoHtml : ''));

		var stateClass = payload.stateClass === 'start' || payload.stateClass === 'paused'
			? payload.stateClass
			: 'standby';
		$('body').removeClass(function (index, className) {
			return (className.match(/\bstate-\S+/g) || []).join(' ');
		}).addClass('state-' + stateClass);

		var phase = typeof payload.phase === 'number' ? payload.phase : 0;
		if (phase < 0) phase = 0;
		if (phase > 3) phase = 3;
		$('body').removeClass(function (index, className) {
			return (className.match(/\bphase-\S+/g) || []).join(' ');
		}).addClass('phase-' + phase);

		var appearance = payload.effectiveAppearance === 'light' ? 'light' : 'dark';
		$('html, body')
			.removeClass(appearance === 'light' ? 'appearance-dark' : 'appearance-light')
			.addClass(appearance === 'light' ? 'appearance-light' : 'appearance-dark');

		var theme = Core.isValidThemeName(payload.theme) ? payload.theme : 'default';
		if (theme !== currentTheme) {
			currentTheme = theme;
			$('#theme-css').attr('href', 'theme/' + currentTheme + '.css');
		}
		$('html, body').removeClass(function (index, className) {
			return (className.match(/\btheme-\S+/g) || []).join(' ');
		}).addClass('theme-' + theme);
	}

	function notifyController(type) {
		var msg = {
			source: 'timekeeper-display',
			type: type
		};
		if (broadcastChannel) {
			try {
				broadcastChannel.postMessage(msg);
			} catch (e) {
			}
		}
		if (window.opener && !window.opener.closed) {
			try {
				window.opener.postMessage(msg, '*');
			} catch (e) {
			}
		}
	}

	function toggleFullscreen() {
		try {
			var docEl = document.documentElement;
			var isFs = document.fullscreenElement || document.webkitFullscreenElement;
			if (!isFs) {
				if (docEl.requestFullscreen) {
					var res = docEl.requestFullscreen();
					if (res && typeof res.catch === 'function') res.catch(function () {});
				} else if (docEl.webkitRequestFullscreen) {
					docEl.webkitRequestFullscreen();
				}
			} else {
				if (document.exitFullscreen) {
					var exitRes = document.exitFullscreen();
					if (exitRes && typeof exitRes.catch === 'function') exitRes.catch(function () {});
				} else if (document.webkitExitFullscreen) {
					document.webkitExitFullscreen();
				}
			}
		} catch (e) {
		}
	}

	try {
		if (typeof BroadcastChannel !== 'undefined') {
			broadcastChannel = new BroadcastChannel('timekeeper-sync');
			broadcastChannel.onmessage = function (event) {
				applyState(event.data);
			};
		}
	} catch (e) {
		broadcastChannel = null;
	}

	window.addEventListener('message', function (event) {
		applyState(event.data);
	});

	$(window).bind('resize', resize_display);
	$(window).bind('orientationchange', resize_display);

	$(document).dblclick(function (event) {
		event.preventDefault();
		toggleFullscreen();
	});

	$(window).on('beforeunload', function () {
		notifyController('display-closed');
		if (broadcastChannel) {
			try {
				broadcastChannel.close();
			} catch (e) {
			}
		}
	});

	resize_display();
	notifyController('request-state');
	setTimeout(function () {
		if (!hasReceivedState) {
			notifyController('request-state');
		}
	}, 300);
});
