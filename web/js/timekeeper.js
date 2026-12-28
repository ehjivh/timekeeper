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
	var engine = new Core.TimerEngine();

	var nletters = 5;
	var last_nletters = 5;
	var lastBroadcastTimeStr = null;
	var lastBroadcastPhase = null;
	var lastBroadcastStateClass = null;

	var loadedcss = Core.DEFAULTS.th;
	var appearanceMode = Core.DEFAULTS.ap;
	var effectiveAppearance = 'dark';
	var userTemplates = loadUserTemplates();
	var displayWindow = null;
	var broadcastChannel = null;
	var systemColorQuery = null;

	var audio_chime1 = new Audio('./wav/chime1.mp3');
	var audio_chime2 = new Audio('./wav/chime2.mp3');
	var audio_chime3 = new Audio('./wav/chime3.mp3');

	$('#time0').val(Core.DEFAULTS.t0);
	$('#time1').val(Core.DEFAULTS.t1);
	$('#time2').val(Core.DEFAULTS.t2);
	$('#time3').val(Core.DEFAULTS.t3);
	$('#info').html(Core.DEFAULTS.m);

	try {
		if (typeof BroadcastChannel !== 'undefined') {
			broadcastChannel = new BroadcastChannel('timekeeper-sync');
			broadcastChannel.onmessage = function (event) {
				handleDisplayMessage(event.data);
			};
		}
	} catch (e) {
		broadcastChannel = null;
	}

	window.addEventListener('message', function (event) {
		handleDisplayMessage(event.data);
	});

	function setTooltip($el, text) {
		$el.attr('title', text).attr('data-original-title', text);
		try {
			if ($el.data('bs.tooltip')) {
				$el.tooltip('fixTitle');
			}
		} catch (e) {
		}
	}

	function playChime(audio) {
		try {
			audio.currentTime = 0;
			var result = audio.play();
			if (result && typeof result.catch === 'function') {
				result.catch(function (err) {
					console.warn('Audio playback prevented:', err);
				});
			}
		} catch (err) {
			console.warn('Audio playback error:', err);
		}
	}

	function loadUserTemplates() {
		try {
			var raw = window.localStorage.getItem(Core.USER_TEMPLATES_STORAGE_KEY);
			if (!raw) {
				return [];
			}
			var parsed = JSON.parse(raw);
			return Core.sanitizeUserTemplates(parsed);
		} catch (e) {
			return [];
		}
	}

	function persistUserTemplates() {
		try {
			window.localStorage.setItem(Core.USER_TEMPLATES_STORAGE_KEY, JSON.stringify(userTemplates));
			return true;
		} catch (e) {
			return false;
		}
	}

	function resolveEffectiveAppearance(mode) {
		if (mode === 'light') {
			return 'light';
		}
		if (mode === 'dark') {
			return 'dark';
		}
		return (systemColorQuery && systemColorQuery.matches) ? 'light' : 'dark';
	}

	function applyAppearance(mode) {
		if (mode !== undefined) {
			appearanceMode = Core.normalizeAppearance(mode);
		}
		effectiveAppearance = resolveEffectiveAppearance(appearanceMode);

		var removeCls = effectiveAppearance === 'light' ? 'appearance-dark' : 'appearance-light';
		var addCls = effectiveAppearance === 'light' ? 'appearance-light' : 'appearance-dark';
		$('html, body').removeClass(removeCls).addClass(addCls);

		if (effectiveAppearance === 'light') {
			$('#main-navbar').removeClass('navbar-inverse');
		} else {
			$('#main-navbar').addClass('navbar-inverse');
		}

		$('#setting-appearance').val(appearanceMode);
		broadcastState(true);
	}

	function initSystemColorWatcher() {
		if (!window.matchMedia) {
			return;
		}
		try {
			systemColorQuery = window.matchMedia('(prefers-color-scheme: light)');
			var handler = function () {
				if (appearanceMode === 'system') {
					applyAppearance('system');
				}
			};
			if (typeof systemColorQuery.addEventListener === 'function') {
				systemColorQuery.addEventListener('change', handler);
			} else if (typeof systemColorQuery.addListener === 'function') {
				systemColorQuery.addListener(handler);
			}
		} catch (e) {
			systemColorQuery = null;
		}
	}

	function ensureThemeOption(themeName) {
		var $sel = $('#setting-theme');
		if ($sel.find('option[value="' + themeName + '"]').length === 0) {
			$sel.append($('<option>').val(themeName).text(themeName + ' (custom)'));
		}
	}

	function applyTheme(themeName) {
		var next = Core.isValidThemeName(themeName) ? themeName : 'default';
		loadedcss = next;
		$('#theme-css').attr('href', 'theme/' + loadedcss + '.css');

		$('html, body').removeClass(function (index, className) {
			return (className.match(/\btheme-\S+/g) || []).join(' ');
		}).addClass('theme-' + loadedcss);

		ensureThemeOption(loadedcss);
		$('#setting-theme').val(loadedcss);
		broadcastState(true);
	}

	function updateModeUI() {
		var isDown = engine.mode === 'down';
		$('#setting-mode').val(engine.mode);
		$('#mode-indicator').text(isDown ? 'DOWN' : 'UP');
		setTooltip($('#mode-indicator'), isDown ? 'Mode: Count Down' : 'Mode: Count Up');

		if (isDown) {
			setTooltip($('#time0'), 'Initial Time (Remaining, M:SS)');
			setTooltip($('#time1'), '1st Bell (Remaining, M:SS)');
			setTooltip($('#time2'), '2nd Bell (Remaining, M:SS)');
			setTooltip($('#time3'), '3rd Bell (Remaining, M:SS)');
		} else {
			setTooltip($('#time0'), 'Initial Time (M:SS)');
			setTooltip($('#time1'), '1st Bell (M:SS)');
			setTooltip($('#time2'), '2nd Bell (M:SS)');
			setTooltip($('#time3'), '3rd Bell (M:SS)');
		}
	}

	function applyMode(mode, shouldResetUI) {
		var normalized = Core.normalizeMode(mode);
		var changed = engine.setMode(normalized);
		updateModeUI();
		if (changed && shouldResetUI) {
			syncStandbyUI();
		} else {
			broadcastState(true);
		}
	}

	function syncInputsToEngine() {
		var ids = ['#time0', '#time1', '#time2', '#time3'];
		var results = [];
		for (var i = 0; i < ids.length; i++) {
			var $input = $(ids[i]);
			var res = Core.tryParseMinutesSeconds($input.val());
			if (res.ok) {
				$input.removeClass('is-invalid');
			} else {
				$input.addClass('is-invalid');
			}
			results.push(res);
		}

		if (results[0].ok) {
			engine.setInitialTime(results[0].ms);
		}
		var b1 = results[1].ok ? results[1].ms : engine.bell1Ms;
		var b2 = results[2].ok ? results[2].ms : engine.bell2Ms;
		var b3 = results[3].ok ? results[3].ms : engine.bell3Ms;
		engine.setBellTimes(b1, b2, b3);

		if (results[0].ok && engine.state === 'standby') {
			show_time();
		}
	}

	function parseHashParams(isInitial) {
		var params = Core.parseHashString(window.location.hash);

		if (params.t0 !== undefined) {
			$('#time0').val(Core.normalizeToMinutesSeconds(params.t0, Core.DEFAULTS.t0));
		}
		if (params.t1 !== undefined) {
			$('#time1').val(Core.normalizeToMinutesSeconds(params.t1, Core.DEFAULTS.t1));
		}
		if (params.t2 !== undefined) {
			$('#time2').val(Core.normalizeToMinutesSeconds(params.t2, Core.DEFAULTS.t2));
		}
		if (params.t3 !== undefined) {
			$('#time3').val(Core.normalizeToMinutesSeconds(params.t3, Core.DEFAULTS.t3));
		}
		if (params.m !== undefined) {
			$('#info').html(DOMPurify.sanitize(params.m));
		}

		var nextTheme = (params.th !== undefined && Core.isValidThemeName(params.th)) ? params.th : 'default';
		var nextAppearance = params.ap !== undefined ? Core.normalizeAppearance(params.ap) : Core.DEFAULTS.ap;
		var nextMode = params.mode !== undefined ? Core.normalizeMode(params.mode) : Core.DEFAULTS.mode;

		applyTheme(nextTheme);
		applyAppearance(nextAppearance);
		applyMode(nextMode, !isInitial);
		syncInputsToEngine();
	}

	function updateHash() {
		var hashstr = Core.buildHashString({
			t0: $('#time0').val(),
			t1: $('#time1').val(),
			t2: $('#time2').val(),
			t3: $('#time3').val(),
			m: $('#info').html(),
			th: loadedcss,
			ap: appearanceMode,
			mode: engine.mode
		});
		$('#seturl').attr('href', hashstr);
		try {
			history.replaceState(undefined, undefined, hashstr);
		} catch (e) {
		}
	}

	function changeStateClass(s) {
		$('body').removeClass(function (index, className) {
			return (className.match(/\bstate-\S+/g) || []).join(' ');
		}).addClass('state-' + s);
	}

	function changePhaseClass(p) {
		$('body').removeClass(function (index, className) {
			return (className.match(/\bphase-\S+/g) || []).join(' ');
		}).addClass('phase-' + p);
	}

	function syncStandbyUI() {
		$('.nav li').removeClass('active');
		$('.nav li#standby').addClass('active');
		$('#state').html('STANDBY');
		changeStateClass('standby');
		changePhaseClass('0');
		show_time();
		broadcastState(true);
	}

	function standby() {
		engine.standby();
		syncStandbyUI();
	}

	function start() {
		if (!engine.start(Date.now())) {
			return;
		}
		$('.nav li').removeClass('active');
		$('.nav li#start').addClass('active');
		$('#state').html('');
		changeStateClass('start');
		try {
			audio_chime1.load();
			audio_chime2.load();
			audio_chime3.load();
		} catch (e) {
		}
		broadcastState(true);
	}

	function pause() {
		if (!engine.pause(Date.now())) {
			return;
		}
		$('.nav li').removeClass('active');
		$('.nav li#pause').addClass('active');
		$('#state').html('PAUSED');
		changeStateClass('paused');
		show_time();
		broadcastState(true);
	}

	function resize_display() {
		var height = $('body').height();
		var width = $('body').width();
		var theight = Math.min(height * 3 / 5, width * 1.95 / nletters);
		$('#time').css('top', (height - theight) / 2 * 1.1);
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

	function buildDisplayPayload() {
		return {
			source: 'timekeeper-controller',
			type: 'state',
			timeStr: engine.getFormattedTime(),
			stateText: engine.getStatusText(),
			stateClass: engine.getStateClass(),
			phase: engine.phase,
			infoHtml: DOMPurify.sanitize($('#info').html()),
			theme: loadedcss,
			effectiveAppearance: effectiveAppearance
		};
	}

	function broadcastState(force) {
		var timeStr = engine.getFormattedTime();
		var stateClass = engine.getStateClass();
		var phase = engine.phase;
		if (
			!force &&
			timeStr === lastBroadcastTimeStr &&
			phase === lastBroadcastPhase &&
			stateClass === lastBroadcastStateClass
		) {
			return;
		}
		lastBroadcastTimeStr = timeStr;
		lastBroadcastPhase = phase;
		lastBroadcastStateClass = stateClass;

		var payload = buildDisplayPayload();
		if (broadcastChannel) {
			try {
				broadcastChannel.postMessage(payload);
			} catch (e) {
			}
		}
		if (displayWindow && !displayWindow.closed) {
			try {
				displayWindow.postMessage(payload, '*');
			} catch (e) {
			}
		}
	}

	function handleDisplayMessage(data) {
		if (!data || data.source !== 'timekeeper-display') {
			return;
		}
		if (data.type === 'request-state') {
			broadcastState(true);
		} else if (data.type === 'display-closed') {
			displayWindow = null;
			$('#setting-dualscreen').prop('checked', false);
			$('#dualscreen-status').text('');
		}
	}

	function show_time() {
		var time_str = engine.getFormattedTime();
		nletters = time_str.length;
		if (nletters !== last_nletters) {
			resize_display();
			last_nletters = nletters;
		}
		$('#time').text(time_str);
		broadcastState(false);
	}

	function set_time(t_str) {
		var parsed = Core.parseTimeFlexible(String(t_str));
		if (!parsed.ok) {
			return false;
		}
		engine.forceSetTime(parsed.ms, Date.now());
		show_time();
		broadcastState(true);
		return true;
	}
	window.set_time = set_time;

	function showTemplateStatus(message, isError) {
		var $status = $('#template-status');
		$status
			.text(message)
			.removeClass('is-error is-success')
			.addClass(isError ? 'is-error' : 'is-success')
			.show();
	}

	function renderTemplateUI(selectedId) {
		var $select = $('#template-select');
		$select.empty();
		$select.append($('<option>').val('').text('-- Template --'));

		var builtIns = Core.getBuiltInTemplates();
		var $builtInGroup = $('<optgroup>').attr('label', 'Built-in');
		for (var i = 0; i < builtIns.length; i++) {
			$builtInGroup.append($('<option>').val(builtIns[i].id).text(builtIns[i].name));
		}
		$select.append($builtInGroup);

		if (userTemplates.length > 0) {
			var $userGroup = $('<optgroup>').attr('label', 'User');
			for (var j = 0; j < userTemplates.length; j++) {
				$userGroup.append($('<option>').val(userTemplates[j].id).text(userTemplates[j].name));
			}
			$select.append($userGroup);
		}

		if (selectedId !== undefined) {
			$select.val(selectedId);
		}

		var $list = $('#user-template-list');
		$list.empty();
		if (userTemplates.length === 0) {
			$list.hide();
			$('#no-user-templates').show();
			$('#template-delete').prop('disabled', true);
		} else {
			for (var k = 0; k < userTemplates.length; k++) {
				var tpl = userTemplates[k];
				var modeLabel = tpl.mode === 'down' ? 'DOWN' : 'UP';
				var summary = tpl.name + ' (' + tpl.t0 + ' / ' + tpl.t1 + ', ' + tpl.t2 + ', ' + tpl.t3 + ' [' + modeLabel + '])';
				$list.append($('<option>').val(tpl.id).text(summary));
			}
			$('#no-user-templates').hide();
			$list.show();
			$('#template-delete').prop('disabled', !$list.val());
		}
	}

	function applyTemplate(templateId) {
		var tpl = Core.findTemplateById(templateId, userTemplates);
		if (!tpl) {
			return;
		}
		$('#time0').val(tpl.t0).removeClass('is-invalid');
		$('#time1').val(tpl.t1).removeClass('is-invalid');
		$('#time2').val(tpl.t2).removeClass('is-invalid');
		$('#time3').val(tpl.t3).removeClass('is-invalid');
		$('#info').html(DOMPurify.sanitize(tpl.m));
		infoline = $('#info').html();

		applyMode(tpl.mode, false);
		syncInputsToEngine();
		standby();
		updateHash();
		broadcastState(true);
	}

	function obs_scene_change(name) {
		if (typeof name !== 'string') {
			return;
		}
		if (name.indexOf(':standby') !== -1 || name.indexOf(':reset') !== -1) {
			standby();
		}
		if (name.indexOf(':start') !== -1) {
			start();
		}
		if (name.indexOf(':pause') !== -1) {
			pause();
		}
	}

	initSystemColorWatcher();
	parseHashParams(true);
	var infoline = $('#info').html();
	renderTemplateUI('');
	standby();
	updateHash();

	$(window).on('hashchange', function () {
		parseHashParams(false);
		infoline = $('#info').html();
		updateHash();
	});

	$('#time0, #time1, #time2, #time3').on('input', function () {
		$('#template-select').val('');
		syncInputsToEngine();
	});

	$('#time0, #time1, #time2, #time3').on('blur change', function () {
		var $input = $(this);
		var res = Core.tryParseMinutesSeconds($input.val());
		if (res.ok) {
			$input.val(Core.formatMinutesSeconds(res.ms)).removeClass('is-invalid');
			syncInputsToEngine();
			updateHash();
			broadcastState(true);
		} else {
			$input.addClass('is-invalid');
		}
	});

	$('#info').on('input', function () {
		$('#template-select').val('');
		broadcastState(true);
	});

	$('#info').blur(function () {
		if (infoline !== $(this).html()) {
			infoline = $(this).html();
			updateHash();
			broadcastState(true);
		}
	});

	$('.nav #standby').click(function (event) {
		event.preventDefault();
		standby();
	});

	$('.nav #start').click(function (event) {
		event.preventDefault();
		start();
	});

	$('.nav #pause').click(function (event) {
		event.preventDefault();
		pause();
	});

	$('.nav #settings-btn').click(function (event) {
		event.preventDefault();
		$('#settings-modal').modal('show');
	});

	$('#time').dblclick(function (event) {
		event.preventDefault();
		var currentInput = Core.formatMinutesSeconds(engine.currentTimeMs);
		var new_time = prompt('Force the time to (M:SS, e.g. 15:00, -5:00, 90:00)', currentInput);
		if (new_time !== null) {
			var parsed = Core.tryParseMinutesSeconds(new_time);
			if (parsed.ok) {
				engine.forceSetTime(parsed.ms, Date.now());
				show_time();
				broadcastState(true);
			} else {
				alert('Invalid time format. Use M:SS (minutes may exceed 59, seconds 0-59, e.g. 15:00, -5:00, 90:00).');
			}
		}
	});

	$('#soundcheck').click(function (event) {
		event.preventDefault();
		try {
			audio_chime1.load();
		} catch (e) {
		}
		playChime(audio_chime1);
	});

	$('#setting-appearance').change(function () {
		applyAppearance($(this).val());
		updateHash();
	});

	$('#setting-theme').change(function () {
		applyTheme($(this).val());
		updateHash();
	});

	$('#setting-mode').change(function () {
		$('#template-select').val('');
		applyMode($(this).val(), true);
		updateHash();
	});

	$('#template-select').change(function () {
		var tplId = $(this).val();
		if (tplId) {
			applyTemplate(tplId);
		}
	});

	$('#user-template-list').change(function () {
		$('#template-delete').prop('disabled', !$(this).val());
	});

	$('#template-save').click(function () {
		var result = Core.saveUserTemplate(userTemplates, {
			name: $('#template-name').val(),
			t0: $('#time0').val(),
			t1: $('#time1').val(),
			t2: $('#time2').val(),
			t3: $('#time3').val(),
			mode: engine.mode,
			m: $('#info').html()
		});
		if (!result.ok) {
			showTemplateStatus(result.error, true);
			return;
		}
		userTemplates = result.userTemplates;
		var savedToStorage = persistUserTemplates();
		renderTemplateUI(result.saved.id);
		$('#template-name').val('');
		if (savedToStorage) {
			showTemplateStatus('Saved template "' + result.saved.name + '".', false);
		} else {
			showTemplateStatus('Saved for this session (localStorage unavailable).', true);
		}
	});

	$('#template-name').keydown(function (event) {
		if (event.which === 13) {
			event.preventDefault();
			$('#template-save').click();
		}
	});

	$('#template-delete').click(function () {
		var id = $('#user-template-list').val();
		if (!id) {
			return;
		}
		var result = Core.deleteUserTemplate(userTemplates, id);
		if (!result.ok) {
			showTemplateStatus('Could not delete template.', true);
			return;
		}
		userTemplates = result.userTemplates;
		persistUserTemplates();
		var nextSelected = $('#template-select').val() === id ? '' : $('#template-select').val();
		renderTemplateUI(nextSelected);
		showTemplateStatus('Template deleted.', false);
	});

	$('#setting-dualscreen').change(function () {
		if ($(this).is(':checked')) {
			try {
				displayWindow = window.open(
					'./display.html',
					'timekeeper-display',
					'width=1024,height=640,menubar=no,toolbar=no,location=no,status=no'
				);
			} catch (e) {
				displayWindow = null;
			}
			if (!displayWindow) {
				$(this).prop('checked', false);
				$('#dualscreen-status').text('Popup blocked. Allow popups or open display.html manually in a separate window.');
			} else {
				$('#dualscreen-status').text('Display window open.');
				setTimeout(function () {
					broadcastState(true);
				}, 150);
			}
		} else {
			if (displayWindow && !displayWindow.closed) {
				try {
					displayWindow.close();
				} catch (e) {
				}
			}
			displayWindow = null;
			$('#dualscreen-status').text('');
		}
	});

	$(window).on('beforeunload', function () {
		if (displayWindow && !displayWindow.closed) {
			try {
				displayWindow.close();
			} catch (e) {
			}
		}
		if (broadcastChannel) {
			try {
				broadcastChannel.close();
			} catch (e) {
			}
		}
	});

	$(window).bind('resize', resize_display);
	$(window).bind('orientationchange', resize_display);

	$('[data-toggle="tooltip"]').tooltip();

	$.timer(100, function () {
		resize_display();

		if (displayWindow && displayWindow.closed) {
			displayWindow = null;
			$('#setting-dualscreen').prop('checked', false);
			$('#dualscreen-status').text('');
		}

		if (engine.state === 'running') {
			var tickRes = engine.tick(Date.now());
			if (tickRes.triggered.length > 0) {
				for (var i = 0; i < tickRes.triggered.length; i++) {
					var ev = tickRes.triggered[i];
					changePhaseClass(String(ev.phase));
					if (ev.bell === 1) {
						playChime(audio_chime1);
						console.log('chime1');
					} else if (ev.bell === 2) {
						playChime(audio_chime2);
						console.log('chime2');
					} else if (ev.bell === 3) {
						playChime(audio_chime3);
						console.log('chime3');
					}
				}
			}
			show_time();
		}
	});

	if (window.obsstudio) {
		window.obsstudio.getCurrentScene(function (scene) {
			if (scene && scene.name) {
				obs_scene_change(scene.name);
			}
		});
		window.addEventListener('obsSceneChanged', function (event) {
			if (event && event.detail && event.detail.name) {
				obs_scene_change(event.detail.name);
			}
		});
	}

	show_time();
});
