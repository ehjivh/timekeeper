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

(function (root, factory) {
	if (typeof module === 'object' && module.exports) {
		module.exports = factory();
	} else {
		root.TimeKeeperCore = factory();
	}
}(typeof self !== 'undefined' ? self : this, function () {
	'use strict';

	var MINUS_SIGN = '\u2212';
	var USER_TEMPLATES_STORAGE_KEY = 'timekeeper.userTemplates.v1';

	var DEFAULTS = {
		t0: '0:00',
		t1: '15:00',
		t2: '20:00',
		t3: '25:00',
		m: 'Click to edit this message.',
		th: 'default',
		ap: 'dark',
		mode: 'up'
	};

	var BUILT_IN_TEMPLATES = [
		{
			id: 'builtin:default',
			name: 'Default',
			t0: '0:00',
			t1: '15:00',
			t2: '20:00',
			t3: '25:00',
			mode: 'up',
			m: 'Click to edit this message.'
		},
		{
			id: 'builtin:standard-15m',
			name: 'Standard 15 min',
			t0: '0:00',
			t1: '12:00',
			t2: '14:00',
			t3: '15:00',
			mode: 'up',
			m: 'Standard Talk (15 min)'
		},
		{
			id: 'builtin:poster-3m',
			name: 'Poster 3 min',
			t0: '3:00',
			t1: '1:00',
			t2: '0:30',
			t3: '0:00',
			mode: 'down',
			m: 'Poster Pitch (3 min)'
		}
	];

	function cloneTemplate(t) {
		return {
			id: t.id,
			name: t.name,
			t0: t.t0,
			t1: t.t1,
			t2: t.t2,
			t3: t.t3,
			mode: t.mode,
			m: t.m
		};
	}

	function isDigitsOnly(str) {
		return typeof str === 'string' && /^\d+$/.test(str);
	}

	function isSafeInt(val) {
		if (typeof Number.isSafeInteger === 'function') {
			return Number.isSafeInteger(val);
		}
		return typeof val === 'number' && isFinite(val) && Math.floor(val) === val && Math.abs(val) <= 9007199254740991;
	}

	function truncTowardZero(val) {
		if (typeof Math.trunc === 'function') {
			return Math.trunc(val);
		}
		return val < 0 ? Math.ceil(val) : Math.floor(val);
	}

	function tryParseMinutesSeconds(input) {
		if (typeof input !== 'string') {
			return { ok: false, ms: 0 };
		}

		var trimmed = input.trim();
		if (trimmed.length === 0) {
			return { ok: false, ms: 0 };
		}

		var isNegative = false;
		var first = trimmed.charAt(0);
		if (first === '-' || first === MINUS_SIGN) {
			isNegative = true;
			trimmed = trimmed.slice(1);
			if (trimmed.length === 0) {
				return { ok: false, ms: 0 };
			}
			var next = trimmed.charAt(0);
			if (next === '-' || next === MINUS_SIGN) {
				return { ok: false, ms: 0 };
			}
		}

		var parts = trimmed.split(/[:\u2236]/);
		if (parts.length !== 2) {
			return { ok: false, ms: 0 };
		}

		if (!isDigitsOnly(parts[0]) || !isDigitsOnly(parts[1])) {
			return { ok: false, ms: 0 };
		}

		var minutes = Number(parts[0]);
		var seconds = Number(parts[1]);
		if (!isSafeInt(minutes) || !isSafeInt(seconds) || seconds > 59) {
			return { ok: false, ms: 0 };
		}

		var totalSeconds = minutes * 60 + seconds;
		if (!isSafeInt(totalSeconds)) {
			return { ok: false, ms: 0 };
		}

		var totalMs = totalSeconds * 1000;
		if (!isSafeInt(totalMs)) {
			return { ok: false, ms: 0 };
		}

		var signedMs = isNegative ? -totalMs : totalMs;
		if (signedMs === 0) {
			signedMs = 0;
		}
		return { ok: true, ms: signedMs };
	}

	function formatMinutesSeconds(ms) {
		var totalSeconds = truncTowardZero(ms / 1000);
		var sign = totalSeconds < 0 ? '-' : '';
		var abs = Math.abs(totalSeconds);
		var minutes = Math.floor(abs / 60);
		var seconds = abs % 60;
		return sign + minutes + ':' + ('00' + seconds).slice(-2);
	}

	function normalizeToMinutesSeconds(input, fallback) {
		var parsed = tryParseMinutesSeconds(input);
		if (parsed.ok) {
			return formatMinutesSeconds(parsed.ms);
		}

		if (typeof input === 'string') {
			var trimmed = input.trim();
			if (trimmed.length > 0) {
				var first = trimmed.charAt(0);
				var negative = first === '-' || first === MINUS_SIGN;
				var body = negative ? trimmed.slice(1) : trimmed;
				if (body.length > 0 && body.charAt(0) !== '-' && body.charAt(0) !== MINUS_SIGN) {
					var parts = body.split(/[:\u2236]/);
					if (parts.length === 1 || parts.length === 3) {
						var allDigits = true;
						for (var i = 0; i < parts.length; i++) {
							if (!isDigitsOnly(parts[i])) {
								allDigits = false;
								break;
							}
						}
						if (allDigits) {
							var totalSeconds = parts.length === 1
								? Number(parts[0])
								: Number(parts[0]) * 3600 + Number(parts[1]) * 60 + Number(parts[2]);
							if (isSafeInt(totalSeconds)) {
								var totalMs = totalSeconds * 1000;
								if (isSafeInt(totalMs)) {
									var signedMs = negative ? -totalMs : totalMs;
									if (signedMs === 0) {
										signedMs = 0;
									}
									return formatMinutesSeconds(signedMs);
								}
							}
						}
					}
				}
			}
		}

		return fallback;
	}

	function parseTimeFlexible(input) {
		var parsed = tryParseMinutesSeconds(input);
		if (parsed.ok) {
			return parsed;
		}
		var normalized = normalizeToMinutesSeconds(input, null);
		if (normalized === null) {
			return { ok: false, ms: 0 };
		}
		return tryParseMinutesSeconds(normalized);
	}

	function formatTime(t) {
		if (t < 0) {
			return MINUS_SIGN + formatTime(-t + 999);
		}
		var h = Math.floor(t / 3600000);
		var m = Math.floor((t - h * 3600000) / 60000);
		var s = Math.floor((t - h * 3600000 - m * 60000) / 1000);
		return ((h > 0) ? (h + ':') : '') + ('00' + m).slice(-2) + ':' + ('00' + s).slice(-2);
	}

	function normalizeAppearance(val) {
		if (typeof val !== 'string') {
			return 'dark';
		}
		var lower = val.trim().toLowerCase();
		if (lower === 'light') {
			return 'light';
		}
		if (lower === 'system') {
			return 'system';
		}
		return 'dark';
	}

	function normalizeMode(val) {
		if (typeof val !== 'string') {
			return 'up';
		}
		var lower = val.trim().toLowerCase();
		if (lower === 'down' || lower === 'countdown') {
			return 'down';
		}
		return 'up';
	}

	function isValidThemeName(val) {
		return typeof val === 'string' && /^[a-zA-Z0-9\-]+$/.test(val);
	}

	function safeDecode(str) {
		try {
			return decodeURIComponent(str.replace(/\+/g, ' '));
		} catch (e) {
			return str.replace(/\+/g, ' ');
		}
	}

	function parseHashString(hash) {
		var hashParams = {};
		if (typeof hash !== 'string') {
			return hashParams;
		}
		var q = hash.charAt(0) === '#' ? hash.substring(1) : hash;
		var r = /([^&;=]+)=?([^&;]*)/g;
		var e;
		while ((e = r.exec(q)) !== null) {
			hashParams[safeDecode(e[1])] = safeDecode(e[2]);
		}
		return hashParams;
	}

	function buildHashString(opts) {
		var t0 = opts && opts.t0 !== undefined ? String(opts.t0) : DEFAULTS.t0;
		var t1 = opts && opts.t1 !== undefined ? String(opts.t1) : DEFAULTS.t1;
		var t2 = opts && opts.t2 !== undefined ? String(opts.t2) : DEFAULTS.t2;
		var t3 = opts && opts.t3 !== undefined ? String(opts.t3) : DEFAULTS.t3;
		var m = opts && opts.m !== undefined ? String(opts.m) : DEFAULTS.m;
		var th = opts && opts.th !== undefined ? String(opts.th) : DEFAULTS.th;
		var ap = opts && opts.ap !== undefined ? normalizeAppearance(opts.ap) : DEFAULTS.ap;
		var mode = opts && opts.mode !== undefined ? normalizeMode(opts.mode) : DEFAULTS.mode;

		var hashstr = '#t0=' + t0
			+ '&t1=' + t1
			+ '&t2=' + t2
			+ '&t3=' + t3
			+ '&m=' + encodeURIComponent(m);

		if (th && th !== 'default' && isValidThemeName(th)) {
			hashstr += '&th=' + encodeURIComponent(th);
		}
		if (ap && ap !== 'dark') {
			hashstr += '&ap=' + encodeURIComponent(ap);
		}
		if (mode && mode !== 'up') {
			hashstr += '&mode=' + encodeURIComponent(mode);
		}
		return hashstr;
	}

	function createUserTemplateId() {
		var rand = Math.floor(Math.random() * 1e9).toString(36);
		return 'user:' + Date.now().toString(36) + '-' + rand;
	}

	function getBuiltInTemplates() {
		var list = [];
		for (var i = 0; i < BUILT_IN_TEMPLATES.length; i++) {
			list.push(cloneTemplate(BUILT_IN_TEMPLATES[i]));
		}
		return list;
	}

	function isBuiltInId(id) {
		if (typeof id !== 'string') {
			return false;
		}
		var trimmed = id.trim().toLowerCase();
		if (!trimmed) {
			return false;
		}
		for (var i = 0; i < BUILT_IN_TEMPLATES.length; i++) {
			if (BUILT_IN_TEMPLATES[i].id.toLowerCase() === trimmed) {
				return true;
			}
		}
		return false;
	}

	function isBuiltInName(name) {
		if (typeof name !== 'string') {
			return false;
		}
		var trimmed = name.trim().toLowerCase();
		if (!trimmed) {
			return false;
		}
		for (var i = 0; i < BUILT_IN_TEMPLATES.length; i++) {
			if (BUILT_IN_TEMPLATES[i].name.toLowerCase() === trimmed) {
				return true;
			}
		}
		return false;
	}

	function sanitizeUserTemplates(list) {
		var result = [];
		if (!Array.isArray(list)) {
			return result;
		}
		var seenIds = {};
		for (var i = 0; i < list.length; i++) {
			var item = list[i];
			if (!item || typeof item !== 'object') {
				continue;
			}
			var name = typeof item.name === 'string' ? item.name.trim() : '';
			if (!name || isBuiltInName(name)) {
				continue;
			}
			var rawId = typeof item.id === 'string' ? item.id.trim() : '';
			var id = (!rawId || isBuiltInId(rawId)) ? createUserTemplateId() : rawId;
			while (Object.prototype.hasOwnProperty.call(seenIds, id)) {
				id = createUserTemplateId();
			}
			seenIds[id] = true;

			result.push({
				id: id,
				name: name,
				t0: normalizeToMinutesSeconds(item.t0, DEFAULTS.t0),
				t1: normalizeToMinutesSeconds(item.t1, DEFAULTS.t1),
				t2: normalizeToMinutesSeconds(item.t2, DEFAULTS.t2),
				t3: normalizeToMinutesSeconds(item.t3, DEFAULTS.t3),
				mode: normalizeMode(item.mode),
				m: typeof item.m === 'string' ? item.m : ''
			});
		}
		return result;
	}

	function getAllTemplates(userTemplates) {
		var all = getBuiltInTemplates();
		var sanitized = sanitizeUserTemplates(userTemplates);
		for (var i = 0; i < sanitized.length; i++) {
			all.push(sanitized[i]);
		}
		return all;
	}

	function findTemplateById(id, userTemplates) {
		if (typeof id !== 'string' || !id) {
			return null;
		}
		for (var i = 0; i < BUILT_IN_TEMPLATES.length; i++) {
			if (BUILT_IN_TEMPLATES[i].id === id) {
				return cloneTemplate(BUILT_IN_TEMPLATES[i]);
			}
		}
		if (Array.isArray(userTemplates)) {
			for (var j = 0; j < userTemplates.length; j++) {
				if (userTemplates[j] && userTemplates[j].id === id) {
					return cloneTemplate(userTemplates[j]);
				}
			}
		}
		return null;
	}

	function saveUserTemplate(userTemplates, payload) {
		var current = sanitizeUserTemplates(userTemplates);
		var rawName = payload && typeof payload.name === 'string' ? payload.name.trim() : '';
		if (!rawName) {
			return { ok: false, error: 'Please enter a template name.', userTemplates: current };
		}
		if (isBuiltInName(rawName)) {
			return { ok: false, error: 'Cannot overwrite a built-in template name.', userTemplates: current };
		}

		var normalized = {
			t0: normalizeToMinutesSeconds(payload.t0, DEFAULTS.t0),
			t1: normalizeToMinutesSeconds(payload.t1, DEFAULTS.t1),
			t2: normalizeToMinutesSeconds(payload.t2, DEFAULTS.t2),
			t3: normalizeToMinutesSeconds(payload.t3, DEFAULTS.t3),
			mode: normalizeMode(payload.mode),
			m: typeof payload.m === 'string' ? payload.m : ''
		};

		var existing = null;
		var lowerName = rawName.toLowerCase();
		for (var i = 0; i < current.length; i++) {
			if (current[i].name.trim().toLowerCase() === lowerName) {
				existing = current[i];
				break;
			}
		}

		var saved;
		if (existing) {
			if (!existing.id || isBuiltInId(existing.id)) {
				existing.id = createUserTemplateId();
			}
			existing.name = rawName;
			existing.t0 = normalized.t0;
			existing.t1 = normalized.t1;
			existing.t2 = normalized.t2;
			existing.t3 = normalized.t3;
			existing.mode = normalized.mode;
			existing.m = normalized.m;
			saved = cloneTemplate(existing);
		} else {
			var created = {
				id: createUserTemplateId(),
				name: rawName,
				t0: normalized.t0,
				t1: normalized.t1,
				t2: normalized.t2,
				t3: normalized.t3,
				mode: normalized.mode,
				m: normalized.m
			};
			current.push(created);
			saved = cloneTemplate(created);
		}

		return { ok: true, saved: saved, userTemplates: current };
	}

	function deleteUserTemplate(userTemplates, id) {
		var current = sanitizeUserTemplates(userTemplates);
		if (typeof id !== 'string' || !id || isBuiltInId(id)) {
			return { ok: false, userTemplates: current };
		}
		var next = [];
		var removed = false;
		for (var i = 0; i < current.length; i++) {
			if (current[i].id === id) {
				removed = true;
			} else {
				next.push(current[i]);
			}
		}
		return { ok: removed, userTemplates: next };
	}

	function TimerEngine() {
		this.mode = 'up';
		this.state = 'standby';
		this.phase = 0;
		this.initialTimeMs = 0;
		this.currentTimeMs = 0;
		this.bell1Ms = 15 * 60 * 1000;
		this.bell2Ms = 20 * 60 * 1000;
		this.bell3Ms = 25 * 60 * 1000;
		this._referenceWallMs = 0;
		this._referenceTimeMs = 0;
		this._lastTickTimeMs = null;
	}

	TimerEngine.prototype.getFormattedTime = function () {
		return formatTime(this.currentTimeMs);
	};

	TimerEngine.prototype.getStatusText = function () {
		if (this.state === 'standby') {
			return 'STANDBY';
		}
		if (this.state === 'paused') {
			return 'PAUSED';
		}
		return '';
	};

	TimerEngine.prototype.getStateClass = function () {
		if (this.state === 'running') {
			return 'start';
		}
		if (this.state === 'paused') {
			return 'paused';
		}
		return 'standby';
	};

	TimerEngine.prototype.setMode = function (mode) {
		var normalized = normalizeMode(mode);
		if (this.mode === normalized) {
			return false;
		}
		this.mode = normalized;
		this.standby();
		return true;
	};

	TimerEngine.prototype.standby = function () {
		this.state = 'standby';
		this.phase = 0;
		this.currentTimeMs = this.initialTimeMs;
		this._lastTickTimeMs = null;
	};

	TimerEngine.prototype.start = function (nowMs) {
		if (this.state === 'running') {
			return false;
		}
		this.state = 'running';
		this._referenceWallMs = nowMs;
		this._referenceTimeMs = this.currentTimeMs;
		this._lastTickTimeMs = this.currentTimeMs;
		return true;
	};

	TimerEngine.prototype.pause = function (nowMs) {
		if (this.state !== 'running') {
			return false;
		}
		this.currentTimeMs = this._computeCurrentTimeMs(nowMs);
		this.state = 'paused';
		this._lastTickTimeMs = null;
		return true;
	};

	TimerEngine.prototype.forceSetTime = function (newTimeMs, nowMs) {
		this.currentTimeMs = newTimeMs;
		this._referenceWallMs = nowMs;
		this._referenceTimeMs = newTimeMs;
		this._lastTickTimeMs = this.state === 'running' ? newTimeMs : null;
	};

	TimerEngine.prototype.setInitialTime = function (ms) {
		this.initialTimeMs = ms;
		if (this.state === 'standby') {
			this.currentTimeMs = ms;
		}
	};

	TimerEngine.prototype.setBellTimes = function (b1, b2, b3) {
		this.bell1Ms = b1;
		this.bell2Ms = b2;
		this.bell3Ms = b3;
	};

	TimerEngine.prototype._computeCurrentTimeMs = function (nowMs) {
		var delta = nowMs - this._referenceWallMs;
		return this.mode === 'down'
			? this._referenceTimeMs - delta
			: this._referenceTimeMs + delta;
	};

	TimerEngine.prototype.tick = function (nowMs) {
		if (this.state !== 'running') {
			return {
				currentTimeMs: this.currentTimeMs,
				formattedTime: formatTime(this.currentTimeMs),
				triggered: []
			};
		}

		var newTimeMs = this._computeCurrentTimeMs(nowMs);
		this.currentTimeMs = newTimeMs;

		var triggered = [];
		if (this._lastTickTimeMs !== null) {
			var prevTimeMs = this._lastTickTimeMs;
			var bells = [
				[1, this.bell1Ms],
				[2, this.bell2Ms],
				[3, this.bell3Ms]
			];
			for (var i = 0; i < bells.length; i++) {
				var bellNum = bells[i][0];
				var bellMs = bells[i][1];
				var crossed = this.mode === 'down'
					? (newTimeMs <= bellMs && bellMs < prevTimeMs)
					: (prevTimeMs < bellMs && bellMs <= newTimeMs);
				if (crossed) {
					this.phase = bellNum;
					triggered.push({ bell: bellNum, phase: bellNum });
				}
			}
		}

		if (
			this._lastTickTimeMs === null ||
			(this.mode === 'down' ? newTimeMs < this._lastTickTimeMs : newTimeMs > this._lastTickTimeMs)
		) {
			this._lastTickTimeMs = newTimeMs;
		}

		return {
			currentTimeMs: this.currentTimeMs,
			formattedTime: formatTime(this.currentTimeMs),
			triggered: triggered
		};
	};

	return {
		MINUS_SIGN: MINUS_SIGN,
		USER_TEMPLATES_STORAGE_KEY: USER_TEMPLATES_STORAGE_KEY,
		DEFAULTS: DEFAULTS,
		BUILT_IN_TEMPLATES: BUILT_IN_TEMPLATES,
		tryParseMinutesSeconds: tryParseMinutesSeconds,
		formatMinutesSeconds: formatMinutesSeconds,
		normalizeToMinutesSeconds: normalizeToMinutesSeconds,
		parseTimeFlexible: parseTimeFlexible,
		formatTime: formatTime,
		normalizeAppearance: normalizeAppearance,
		normalizeMode: normalizeMode,
		isValidThemeName: isValidThemeName,
		parseHashString: parseHashString,
		buildHashString: buildHashString,
		getBuiltInTemplates: getBuiltInTemplates,
		isBuiltInId: isBuiltInId,
		isBuiltInName: isBuiltInName,
		sanitizeUserTemplates: sanitizeUserTemplates,
		getAllTemplates: getAllTemplates,
		findTemplateById: findTemplateById,
		saveUserTemplate: saveUserTemplate,
		deleteUserTemplate: deleteUserTemplate,
		TimerEngine: TimerEngine
	};
}));
