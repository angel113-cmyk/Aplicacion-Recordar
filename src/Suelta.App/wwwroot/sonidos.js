// Sonidos y vibración de Suelta, sintetizados aquí (sin archivos de audio): sube = abre, baja = suelta,
// arpegio cálido = guardado. Se llaman desde Blazor con suelta.sonar("guardar").
(function () {
    var AC = null, MB = null;

    function ac() {
        try {
            if (!AC) {
                var A = window.AudioContext || window.webkitAudioContext;
                AC = new A();
                var g = AC.createGain(); g.gain.value = 3.4;
                var k = AC.createDynamicsCompressor(); k.threshold.value = -14; k.ratio.value = 6;
                g.connect(k); k.connect(AC.destination); MB = g;
            }
            if (AC.state === "suspended") AC.resume();
            return AC;
        } catch (e) { return null; }
    }
    // El navegador solo deja sonar después de un toque: se prepara con el primero.
    ["pointerdown", "touchstart", "keydown"].forEach(function (ev) { document.addEventListener(ev, ac, { passive: true }); });

    // Nota suave tipo campanita: fundamental + parciales que se apagan rápido.
    function note(f, t, d, v, o) {
        o = o || {};
        var c = ac(); if (!c) return;
        var T = c.currentTime + t;
        var out = c.createGain(); out.gain.value = v;
        var lp = c.createBiquadFilter(); lp.type = "lowpass"; lp.frequency.value = o.lp || 5200;
        out.connect(lp); lp.connect(MB);
        [[1, 1, "sine"], [2.01, 0.28, "sine"], [3.02, 0.1, "sine"]].forEach(function (p, k) {
            var m = p[0], a = p[1], ty = p[2];
            var os = c.createOscillator(), g = c.createGain();
            os.type = o.type && k === 0 ? o.type : ty;
            os.frequency.setValueAtTime(o.from ? o.from * m : f * m, T);
            if (o.from) os.frequency.exponentialRampToValueAtTime(f * m, T + (o.glide || 0.08));
            g.gain.setValueAtTime(0.0001, T);
            g.gain.exponentialRampToValueAtTime(a, T + 0.012);
            g.gain.exponentialRampToValueAtTime(0.0001, T + d / (k ? 1 + k * 0.6 : 1));
            os.connect(g); g.connect(out); os.start(T); os.stop(T + d + 0.05);
        });
    }

    function thump(t, v) {
        var c = ac(); if (!c) return;
        var T = c.currentTime + t, os = c.createOscillator(), g = c.createGain();
        os.frequency.setValueAtTime(150, T); os.frequency.exponentialRampToValueAtTime(55, T + 0.14);
        g.gain.setValueAtTime(v, T); g.gain.exponentialRampToValueAtTime(0.0001, T + 0.18);
        os.connect(g); g.connect(MB); os.start(T); os.stop(T + 0.2);
    }

    var SND = {
        empezar: function () { note(659, 0, 0.16, 0.16, { from: 494, glide: 0.07 }); note(988, 0.07, 0.2, 0.13); },
        detener: function () { note(784, 0, 0.14, 0.14); note(523, 0.08, 0.26, 0.15, { from: 700, glide: 0.09 }); },
        guardar: function () {
            thump(0, 0.22);
            [523, 659, 784, 1047].forEach(function (f, k) { note(f, 0.05 + k * 0.075, 0.55, 0.13); });
            note(1568, 0.42, 0.5, 0.07);
        },
        hecho: function () { note(560, 0, 0.12, 0.17, { from: 330, glide: 0.05 }); note(1320, 0.07, 0.3, 0.1); },
        posponer: function () { note(698, 0, 0.2, 0.13); note(523, 0.11, 0.3, 0.13); },
        eliminar: function () { note(300, 0, 0.18, 0.15, { type: "triangle", from: 420, glide: 0.1 }); },
        deshacer: function () { note(440, 0, 0.12, 0.12); note(660, 0.07, 0.2, 0.12); }
    };
    var VIB = { empezar: 15, detener: [20, 40, 20], guardar: [30, 50, 30], hecho: 12, eliminar: 20 };

    window.suelta = window.suelta || {};
    window.suelta.sonar = function (nombre) {
        try { SND[nombre] && SND[nombre](); } catch (e) { }
        try { VIB[nombre] && navigator.vibrate && navigator.vibrate(VIB[nombre]); } catch (e) { }
    };

    // El orbe va hasta donde se tocó la pantalla (sin salirse ni subir demasiado) y vuelve a su sitio.
    window.suelta.colocarOrbe = function (x, y) {
        var e = document.querySelector(".escenario"); if (!e) return;
        var ox = parseFloat(e.style.getPropertyValue("--ox")) || 0, oy = parseFloat(e.style.getPropertyValue("--oy")) || 0;
        var r = e.getBoundingClientRect(), W = window.innerWidth, H = window.innerHeight, h = 95;
        var cx = r.left + r.width / 2 - ox, cy = r.top + r.height / 2 - oy;
        var tx = Math.max(h, Math.min(W - h, x)), ty = Math.max(H * 0.58, Math.min(cy, y));
        e.style.setProperty("--ox", (tx - cx) + "px"); e.style.setProperty("--oy", Math.min(0, ty - cy) + "px");
    };
    window.suelta.centrarOrbe = function () {
        var e = document.querySelector(".escenario");
        if (e) { e.style.setProperty("--ox", "0px"); e.style.setProperty("--oy", "0px"); }
    };
})();
