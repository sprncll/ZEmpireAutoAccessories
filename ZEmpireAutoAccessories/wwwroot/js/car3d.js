// The walkaround car in 3D, shaped like a real car of the vehicle's class
// (a Vios for a sedan, a Fortuner for an SUV, a Hiace for a van - see
// CarBodyStyle). Built from the same outlines as the 2D drawing
// (ChecklistDiagram.ProfileJson):
//
//  - the body is lofted: cross-sections from bumper to bumper, each as wide
//    as the top view and as tall as the side view at that point, with a
//    rounded side, a shoulder, glass that leans in and a curved roof, cut by
//    the wheel arches;
//  - the checklist drawing itself is painted onto it as its texture (the
//    side views on the flanks, the top view on the hood, roof and trunk, and
//    a front and back view drawn here), so a door is exactly the door on the
//    drawing, coloured the same as its row;
//  - a tap reads which panel is under it from a second, hidden copy of that
//    painting, each panel in its own colour.
import * as THREE from '../lib/three/three.module.min.js';
import { OrbitControls } from '../lib/three/OrbitControls.js';

const PAINT = '#eef0f3';        // pearl white
const GLASS = '#1c2530';
const HEAD = '#dfe6ee';
const TAIL = '#b4242c';
const SEAM = 'rgba(38,44,54,.78)';
const UNDER = '#1b1e23';

const isGlass = key => /WS$|Window|Sunroof/.test(key);
const isLight = key => /light/i.test(key);

// --- colour helpers ---------------------------------------------------------
function rgb(hex) {
    const h = hex.replace('#', '');
    const n = parseInt(h.length === 3 ? h.split('').map(c => c + c).join('') : h, 16);
    return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
}
function mix(a, b, t) {
    const x = rgb(a), y = rgb(b);
    return '#' + x.map((v, i) => Math.round(v + (y[i] - v) * t).toString(16).padStart(2, '0')).join('');
}

// --- outlines ---------------------------------------------------------------
// Where a vertical line at x crosses a closed outline: [highest, lowest] y,
// or null when it misses.
function crossing(pts, x) {
    let lo = Infinity, hi = -Infinity;
    const n = pts.length / 2;
    for (let i = 0; i < n; i++) {
        const ax = pts[i * 2], ay = pts[i * 2 + 1];
        const j = (i + 1) % n, bx = pts[j * 2], by = pts[j * 2 + 1];
        if ((x < Math.min(ax, bx)) || (x > Math.max(ax, bx))) { continue; }
        const ys = ax === bx ? [ay, by] : [ay + (by - ay) * (x - ax) / (bx - ax)];
        for (const y of ys) { lo = Math.min(lo, y); hi = Math.max(hi, y); }
    }
    return lo === Infinity ? null : [lo, hi];
}

function rect(cx, cy, z0, z1, y0, y1) {
    return [cx + z0, cy + y0, cx + z1, cy + y0, cx + z1, cy + y1, cx + z0, cy + y1];
}
function roundRect(cx, cy, z0, z1, y0, y1, r) {
    r = Math.min(r, (z1 - z0) / 2, (y1 - y0) / 2);
    const pts = [];
    const corner = (x, y, a0) => {
        for (let i = 0; i <= 4; i++) {
            const a = (a0 + i * 22.5) * Math.PI / 180;
            pts.push(cx + x + r * Math.cos(a), cy + y + r * Math.sin(a));
        }
    };
    corner(z1 - r, y0 + r, 270); corner(z1 - r, y1 - r, 0);
    corner(z0 + r, y1 - r, 90); corner(z0 + r, y0 + r, 180);
    return pts;
}
function trapezoid(cx, cy, zb, zt, yb, yt) {
    return [cx - zb, cy + yb, cx + zb, cy + yb, cx + zt, cy + yt, cx - zt, cy + yt];
}

export function mount(box, opts) {
    const { profile: P, palette, keyPanels, names, tones, onPick } = opts;
    box.innerHTML = '';
    let running = false, idle = 0, gone = false;   // the draw loop's state; see wake()

    // Drawing px -> world: 100 px is a metre-ish unit; the car faces -x and
    // its left side is +z, the side the camera starts on.
    const G = P.ground;
    const wx = x => (x - 500) / 100;
    const wy = y => (G - y) / 100;
    const wheels = P.wheels;
    const W = P.halfWidth;                         // px

    // --- the painting the body wears ------------------------------------------
    // Atlas layout, in drawing px: the drawing as it is (right side, top,
    // left side), then below it a front view and a rear view, then a dark
    // strip for the underside.
    const FY = P.height + 10, FX = 250, RX = 750;
    const UY = FY + G + 14;
    const AH = UY + 30;
    const pieces = [];   // {key, pts, glass, light, id}
    const idOf = (key, fallback) =>
        keyPanels[key] != null ? keyPanels[key] : fallback && keyPanels[fallback] != null ? keyPanels[fallback] : null;
    function piece(key, pts, fallback) {
        const id = idOf(key, fallback);
        if (key === 'Sunroof' && id == null) { return; }   // the shop does not do sunroofs
        pieces.push({ key, pts, id, glass: isGlass(key), light: isLight(key), head: /Head/.test(key) });
    }

    for (const s of P.shapes) {
        if (/^Mirror/.test(s.key)) { continue; }                         // a mesh of its own
        if (s.view !== 'top' && /WS$/.test(s.key)) { continue; }         // a pillar here: the glass is on the front and top
        if (s.view === 'top' && /Window/.test(s.key)) { continue; }      // side glass is on the sides
        piece(s.key, s.points, s.fallback);
    }

    // The front and the back, drawn here: x across the car (+ is its left),
    // y the drawing's own heights.
    const hl = P.headlight, tl = P.tailLight, ch = P.cabinHalf;
    const bt = P.bumperTop, rbt = P.rearBumperTop, sill = P.sill;
    piece('Front Bumper', rect(FX, FY, -W, W, bt, sill + 12));
    piece('Front WS', trapezoid(FX, FY, ch * 0.96, ch * 0.8, P.belt - 2, P.roof + (P.belt - P.roof) * 0.06));
    piece('Headlight Left', roundRect(FX, FY, W * 0.5, W * 0.97, hl[0], hl[1], 7));
    piece('Headlight Right', roundRect(FX, FY, -W * 0.97, -W * 0.5, hl[0], hl[1], 7));
    piece('Rear Bumper', rect(RX, FY, -W, W, rbt, sill + 12));
    const kind = P.rearKind;
    if (kind === 'bed') {
        piece('Trunk', rect(RX, FY, -W * 0.82, W * 0.82, P.deck + 2, rbt));
        piece('Tail Light Left', roundRect(RX, FY, W * 0.84, W * 0.98, P.deck + 6, rbt - 8, 4));
        piece('Tail Light Right', roundRect(RX, FY, -W * 0.98, -W * 0.84, P.deck + 6, rbt - 8, 4));
    } else {
        const trunkTop = kind === 'notch' ? P.deck + 2 : P.belt;
        const half = kind === 'notch' ? 0.6 : kind === 'box' ? 0.56 : 0.6;
        piece('Trunk', rect(RX, FY, -W * half, W * half, trunkTop, rbt));
        piece('Tail Light Left', roundRect(RX, FY, W * (half + 0.02), W * 0.97, tl[0], tl[1], 6));
        piece('Tail Light Right', roundRect(RX, FY, -W * 0.97, -W * (half + 0.02), tl[0], tl[1], 6));
    }
    piece('Rear WS', trapezoid(RX, FY, ch * 0.92, ch * 0.78, P.belt - 4, P.roof + (P.belt - P.roof) * 0.1));

    // Painted on, not panels: plates, the grille, door handles.
    function decorate(ctx) {
        const glassy = (pts, fill) => { path(ctx, pts); ctx.fillStyle = fill; ctx.fill(); };
        // Grille between the headlights, and an intake low in the bumper.
        glassy(roundRect(FX, FY, -W * 0.46, W * 0.46, hl[0] + (hl[1] - hl[0]) * 0.25, bt - 3, 8), '#22262d');
        ctx.strokeStyle = 'rgba(160,168,180,.55)'; ctx.lineWidth = 1;
        for (let y = hl[0] + (hl[1] - hl[0]) * 0.25 + 6; y < bt - 5; y += 6) {
            ctx.beginPath(); ctx.moveTo(FX - W * 0.43, FY + y); ctx.lineTo(FX + W * 0.43, FY + y); ctx.stroke();
        }
        ctx.globalAlpha = 0.6;
        glassy(roundRect(FX, FY, -W * 0.55, W * 0.55, bt + (sill - bt) * 0.5, sill - (sill - bt) * 0.12, 6), '#1d2025');
        ctx.globalAlpha = 1;
        // Plates: white, with the letters as two dark strokes.
        const plate = (cx, y) => {
            const hw = W * 0.2, hh = W * 0.075;
            glassy(roundRect(cx, FY, -hw, hw, y - hh, y + hh, 2), '#f8f9fb');
            ctx.strokeStyle = '#2b3240'; ctx.lineWidth = 0.8; path(ctx, roundRect(cx, FY, -hw, hw, y - hh, y + hh, 2)); ctx.stroke();
            ctx.fillStyle = '#2b3240';
            ctx.fillRect(cx - hw * 0.7, FY + y - hh * 0.35, hw * 0.55, hh * 0.7);
            ctx.fillRect(cx + hw * 0.1, FY + y - hh * 0.35, hw * 0.6, hh * 0.7);
        };
        plate(FX, bt + (sill - bt) * 0.28);
        plate(RX, kind === 'bed' ? rbt + (sill - rbt) * 0.35 : rbt - (rbt - (kind === 'notch' ? P.deck : P.belt)) * 0.3);
        // Door handles, near the back edge of each door, a little under the window.
        for (const p of pieces) {
            if (!/^(Front|Rear) Door/.test(p.key)) { continue; }
            const xs = p.pts.filter((_, i) => i % 2 === 0), ys = p.pts.filter((_, i) => i % 2 === 1);
            const x1 = Math.max(...xs) - (Math.max(...xs) - Math.min(...xs)) * (/^Rear/.test(p.key) ? 0.3 : 0.2);
            const y0 = Math.min(...ys) + 12;
            glassy(roundRect(0, 0, x1 - 13, x1 + 13, y0, y0 + 5, 2.5), 'rgba(40,46,56,.55)');
            glassy(roundRect(0, 0, x1 - 11, x1 + 11, y0 + 0.6, y0 + 2.2, 1), 'rgba(255,255,255,.7)');
        }
    }

    function path(ctx, pts) {
        ctx.beginPath();
        ctx.moveTo(pts[0], pts[1]);
        for (let i = 2; i < pts.length; i += 2) { ctx.lineTo(pts[i], pts[i + 1]); }
        ctx.closePath();
    }

    let hoverId = null;
    function fillOf(p) {
        const base = p.glass ? GLASS : p.light ? (p.head ? HEAD : TAIL) : PAINT;
        const tone = p.id != null ? tones[p.id] : null;
        let fill = base;
        if (tone && tone !== 'NotRecorded' && tone !== 'NotApplicable') {
            const c = (palette[tone] || palette.NotRecorded).stroke;
            fill = p.glass ? mix(c, GLASS, 0.35) : mix(c, '#ffffff', 0.3);
        } else if (tone === 'NotApplicable') {
            fill = mix(base, '#9aa2ae', 0.35);
        }
        return p.id != null && p.id === hoverId ? mix(fill, '#ffffff', 0.35) : fill;
    }

    const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
    const S = renderer.capabilities.maxTextureSize >= 4096 && AH * 2 <= 4096 ? 2 : 1;
    const atlas = document.createElement('canvas');
    atlas.width = 1000 * S; atlas.height = Math.ceil(AH * S);
    const actx = atlas.getContext('2d');
    function paint() {
        actx.setTransform(S, 0, 0, S, 0, 0);
        actx.fillStyle = PAINT; actx.fillRect(0, 0, 1000, AH);
        actx.fillStyle = UNDER; actx.fillRect(0, UY, 1000, AH - UY);
        actx.lineJoin = 'round';
        for (const p of pieces) {
            path(actx, p.pts);
            actx.fillStyle = fillOf(p);
            actx.fill();
            if (p.id != null && tones[p.id] === 'NotApplicable') {
                actx.save(); actx.clip();
                actx.strokeStyle = 'rgba(90,98,112,.45)'; actx.lineWidth = 1.2;
                const xs = p.pts.filter((_, i) => i % 2 === 0), ys = p.pts.filter((_, i) => i % 2 === 1);
                const x0 = Math.min(...xs), x1 = Math.max(...xs), y0 = Math.min(...ys), y1 = Math.max(...ys);
                for (let x = x0 - (y1 - y0); x < x1; x += 7) {
                    actx.beginPath(); actx.moveTo(x, y1); actx.lineTo(x + (y1 - y0), y0); actx.stroke();
                }
                actx.restore();
            }
            path(actx, p.pts);
            actx.strokeStyle = p.glass ? '#0d1116' : p.id != null && p.id === hoverId ? '#2563eb' : SEAM;
            actx.lineWidth = p.glass ? 2.2 : p.id != null && p.id === hoverId ? 2 : 1.1;
            actx.stroke();
        }
        decorate(actx);
        texture.needsUpdate = true;
    }
    const texture = new THREE.CanvasTexture(atlas);
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.anisotropy = Math.min(8, renderer.capabilities.getMaxAnisotropy());

    // The hidden copy for taps: each piece filled with its own colour.
    const ids = document.createElement('canvas');
    ids.width = 1000; ids.height = Math.ceil(AH);
    const ictx = ids.getContext('2d', { willReadFrequently: true });
    pieces.forEach((p, i) => { path(ictx, p.pts); ictx.fillStyle = `rgb(${i + 1},77,151)`; ictx.fill(); });
    const idPixels = ictx.getImageData(0, 0, ids.width, ids.height).data;
    function pieceAt(uv) {
        const x = Math.floor(uv.x * 1000), y = Math.floor((1 - uv.y) * AH);
        if (x < 0 || y < 0 || x >= ids.width || y >= ids.height) { return null; }
        const o = (y * ids.width + x) * 4;
        if (idPixels[o + 1] !== 77 || idPixels[o + 2] !== 151) { return null; }   // a blended edge, or no panel
        return pieces[idPixels[o] - 1] || null;
    }

    // --- the body -------------------------------------------------------------
    const cabinXs = P.cabin.filter((_, i) => i % 2 === 0);
    const cab0 = Math.min(...cabinXs), cab1 = Math.max(...cabinXs);
    const archTop = w => w.y - w.arch;

    // Sections along the car: every 3 px, and either side of each arch's edge
    // so the arch is cut cleanly.
    let xs = [];
    for (let x = P.front; x < P.rear; x += 3) { xs.push(x); }
    xs.push(P.rear);
    for (const w of wheels) { xs.push(w.x - w.arch - 0.4, w.x - w.arch + 0.4, w.x + w.arch - 0.4, w.x + w.arch + 0.4); }
    xs = [...new Set(xs.map(x => Math.round(x * 100) / 100))].sort((a, b) => a - b);

    const sec = xs.map(x => {
        const body = crossing(P.body, x) || [P.sill, P.sill];
        const top = crossing(P.topBody, x);
        let bottom = body[1];
        for (const w of wheels) {
            const dx = x - w.x;
            if (Math.abs(dx) < w.arch) { bottom = Math.min(bottom, w.y - Math.sqrt(w.arch * w.arch - dx * dx)); }
        }
        const cab = x >= cab0 && x <= cab1 ? crossing(P.cabin, x) : null;
        return { x, top: body[0], bottom, half: top ? Math.max(0, P.topCenter - top[0]) : 0, cabin: cab ? cab[0] : null };
    });
    // Ease the corners of the glass house: where the windshield meets the roof.
    for (let pass = 0; pass < 4; pass++) {
        const c = sec.map(s => s.cabin);
        for (let i = 1; i < sec.length - 1; i++) {
            if (c[i] == null || c[i - 1] == null || c[i + 1] == null) { continue; }
            sec[i].cabin = Math.min(sec[i].top, (c[i - 1] + 2 * c[i] + c[i + 1]) / 4);
        }
    }

    // One cross-section: from the middle underneath, round the car's left
    // side (+z), to the middle on top.
    function ring(s) {
        const w = s.half / 100, B = wy(s.bottom), T = Math.max(B, wy(s.top)), span = T - B;
        const crown = Math.min(0.03, w * 0.04);
        const crownY = z => T + crown * (1 - Math.min(1, (z / (w || 1)) ** 2));
        const pts = [
            [0, B], [0.55 * w, B], [0.82 * w, B],
            [0.93 * w, B + 0.03 * span], [0.975 * w, B + 0.15 * span], [w, B + 0.4 * span],
            [0.997 * w, B + 0.62 * span], [0.98 * w, B + 0.8 * span], [0.95 * w, B + 0.92 * span],
            [0.91 * w, B + 0.98 * span],
        ];
        // The glass house sits on the shoulders, narrower than the body.
        const t = s.cabin != null ? (s.x - cab0) / (cab1 - cab0) : 0;
        const cw = Math.min(ch / 100 * (0.94 + 0.06 * Math.sin(Math.PI * t)), 0.86 * w);
        for (const f of [0.88, 0.5, 0]) {
            const z = cw + (0.88 * w - cw) * f;
            pts.push([z, crownY(z)]);
        }
        const yb = crownY(cw);
        const h = s.cabin != null ? Math.max(0, wy(s.cabin) - yb) : 0;
        const k = Math.min(1, h / 0.25);
        const tumble = 0.14 * h, rr = Math.min(0.07, h * 0.4);
        pts.push([cw - tumble * 0.35, yb + (h - rr) * 0.5]);
        pts.push([cw - tumble, yb + h - rr]);
        const cx = cw - tumble - rr, cy = yb + h - rr;
        for (const a of [30, 60, 90]) {
            const r = a * Math.PI / 180;
            pts.push([cx + rr * Math.cos(r), cy + rr * Math.sin(r)]);
        }
        for (const f of [0.66, 0.33, 0]) {
            const z = cx * f;
            const roof = yb + h + 0.035 * k * (1 - f * f);
            pts.push([z, crownY(z) + (roof - crownY(z)) * k]);
        }
        return pts;
    }

    const rings = sec.map(ring);
    const N = rings[0].length;
    const M = 2 * N - 2;   // round the whole section: the right side is the left mirrored
    const pos = [];
    sec.forEach((s, i) => {
        const r = rings[i];
        for (let j = 0; j < M; j++) {
            const p = j < N ? r[j] : r[M - j];
            pos.push(wx(s.x), p[1], j < N ? p[0] : -p[0]);
        }
    });
    const index = [];
    for (let i = 0; i < sec.length - 1; i++) {
        for (let j = 0; j < M; j++) {
            const a = i * M + j, b = i * M + (j + 1) % M, c = (i + 1) * M + j, d = (i + 1) * M + (j + 1) % M;
            index.push(a, c, b, b, c, d);
        }
    }
    let geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    geo.setIndex(index);
    geo.computeVertexNormals();
    // Facing out? The middle of the roof must face up.
    const mid = Math.floor(sec.length / 2) * M + (N - 1);
    if (geo.attributes.normal.getY(mid) < 0) {
        for (let i = 0; i < index.length; i += 3) { const t = index[i + 1]; index[i + 1] = index[i + 2]; index[i + 2] = t; }
        geo.setIndex(index);
        geo.computeVertexNormals();
    }
    geo = geo.toNonIndexed();

    // Which part of the painting each triangle wears, by the way it faces.
    const archTopY = Math.max(...wheels.map(w => wy(archTop(w))));
    const xIn = wx(wheels[0].x - wheels[0].arch - 2), xOut = wx(wheels[wheels.length - 1].x + wheels[wheels.length - 1].arch + 2);
    const p3 = geo.attributes.position, uvs = new Float32Array(p3.count * 2);
    const A = new THREE.Vector3(), Bv = new THREE.Vector3(), C = new THREE.Vector3(), n = new THREE.Vector3(), e = new THREE.Vector3();
    for (let t = 0; t < p3.count; t += 3) {
        A.fromBufferAttribute(p3, t); Bv.fromBufferAttribute(p3, t + 1); C.fromBufferAttribute(p3, t + 2);
        n.subVectors(Bv, A).cross(e.subVectors(C, A)).normalize();
        const cy = (A.y + Bv.y + C.y) / 3, cxw = (A.x + Bv.x + C.x) / 3;
        let map;
        // The edges of a wheel arch face forward or back, but belong to the side.
        const archEdge = Math.abs(n.x) > 0.5 && cy < archTopY + 0.01 && cxw > xIn && cxw < xOut;
        if (n.y < -0.5) {
            map = () => [12, UY + 12];                                                   // underneath
        } else if (Math.abs(n.z) > 0.5 || archEdge) {
            const czw = (A.z + Bv.z + C.z) / 3;
            const off = (archEdge ? czw : n.z) > 0 ? P.leftOffset : 0;                   // the left side is drawn lower down
            map = v => [v.x * 100 + 500, G - v.y * 100 + off];
        } else if (n.y > Math.abs(n.x)) {
            map = v => [v.x * 100 + 500, P.topCenter + v.z * 100];                       // the top view: the right side at the top
        } else {
            const cx = n.x < 0 ? FX : RX;
            map = v => [cx + v.z * 100, FY + G - v.y * 100];
        }
        for (const [k, v] of [[0, A], [1, Bv], [2, C]]) {
            const [u, y] = map(v);
            uvs[(t + k) * 2] = u / 1000;
            uvs[(t + k) * 2 + 1] = 1 - y / AH;
        }
    }
    geo.setAttribute('uv', new THREE.BufferAttribute(uvs, 2));

    const scene = new THREE.Scene();
    const car = new THREE.Group();
    scene.add(car);

    const paintMat = new THREE.MeshPhysicalMaterial({
        map: texture, roughness: 0.38, metalness: 0.08,
        clearcoat: 1, clearcoatRoughness: 0.06, envMapIntensity: 1.0,
    });
    const body = new THREE.Mesh(geo, paintMat);
    car.add(body);
    paint();

    // --- wheels and arches -----------------------------------------------------
    const halfAt = x => { const c = crossing(P.topBody, x); return c ? (P.topCenter - c[0]) / 100 : W / 100; };
    const tyreMat = new THREE.MeshStandardMaterial({ color: 0x1c1d20, roughness: 0.92 });
    const rimMat = new THREE.MeshStandardMaterial({ color: 0xc9ced6, roughness: 0.28, metalness: 0.9 });
    const darkMat = new THREE.MeshStandardMaterial({ color: 0x15171a, roughness: 0.85, side: THREE.DoubleSide });
    const disposables = [geo, texture, paintMat, tyreMat, rimMat, darkMat];

    function wheel(w) {
        const R = w.r / 100 * 0.985, tw = R * 0.66, rim = R * 0.66;
        const g = new THREE.Group();
        const tyre = new THREE.LatheGeometry([
            [rim * 1.02, -tw * 0.45], [R * 0.9, -tw * 0.5], [R * 0.985, -tw * 0.4], [R, -tw * 0.16],
            [R, tw * 0.16], [R * 0.985, tw * 0.4], [R * 0.9, tw * 0.5], [rim * 1.02, tw * 0.45],
        ].map(([a, b]) => new THREE.Vector2(a, b)), 48);
        tyre.rotateX(Math.PI / 2);
        g.add(new THREE.Mesh(tyre, tyreMat));
        // The inside of the rim, dark, seen between the spokes.
        const barrel = new THREE.CylinderGeometry(rim, rim, tw * 0.85, 32, 1, true);
        barrel.rotateX(Math.PI / 2);
        g.add(new THREE.Mesh(barrel, darkMat));
        const back = new THREE.CircleGeometry(rim, 32);
        back.translate(0, 0, -tw * 0.1);
        g.add(new THREE.Mesh(back, darkMat));
        // Five spokes: a disc with five windows cut in it.
        const face = new THREE.Shape();
        face.absarc(0, 0, rim, 0, Math.PI * 2, false);
        for (let k = 0; k < 5; k++) {
            const a0 = (k * 72 + 13) * Math.PI / 180, a1 = ((k + 1) * 72 - 13) * Math.PI / 180;
            const hole = new THREE.Path();
            hole.absarc(0, 0, rim * 0.84, a0, a1, false);
            hole.absarc(0, 0, rim * 0.36, a1 - 0.12, a0 + 0.12, true);
            hole.closePath();
            face.holes.push(hole);
        }
        const spokes = new THREE.ExtrudeGeometry(face, { depth: 0.025, bevelEnabled: true, bevelThickness: 0.008, bevelSize: 0.006, bevelSegments: 2, curveSegments: 24 });
        spokes.translate(0, 0, tw * 0.3);
        g.add(new THREE.Mesh(spokes, rimMat));
        const cap = new THREE.CylinderGeometry(rim * 0.2, rim * 0.22, 0.03, 24);
        cap.rotateX(Math.PI / 2);
        cap.translate(0, 0, tw * 0.3 + 0.035);
        g.add(new THREE.Mesh(cap, rimMat));
        disposables.push(tyre, barrel, back, spokes, cap);
        return g;
    }
    for (const w of wheels) {
        const half = halfAt(w.x);
        const R = w.r / 100, tw = R * 0.66 * 0.985;
        for (const side of [1, -1]) {
            const g = wheel(w);
            g.position.set(wx(w.x), wy(w.y), side * (half - tw / 2 - 0.03));
            if (side < 0) { g.rotation.y = Math.PI; }
            car.add(g);
            // The arch liner: a dark half-tube over the tyre.
            const liner = new THREE.CylinderGeometry(w.arch / 100, w.arch / 100, 0.44, 28, 1, true, Math.PI / 2, Math.PI);
            liner.rotateX(Math.PI / 2);
            liner.translate(wx(w.x), wy(w.y), side * (half - 0.23));
            car.add(new THREE.Mesh(liner, darkMat));
            disposables.push(liner);
        }
    }

    // Roof rails on the SUVs and MPVs.
    if (/suv|mpv|crossover/.test(P.style)) {
        const roofY = wy(P.roof);
        const len = (cab1 - cab0) / 100 * 0.5;
        const rail = new THREE.BoxGeometry(len, 0.035, 0.035);
        disposables.push(rail);
        for (const side of [1, -1]) {
            const m = new THREE.Mesh(rail, darkMat);
            m.position.set(wx(cab0 + (cab1 - cab0) * 0.6), roofY + 0.03, side * ch / 100 * 0.62);
            car.add(m);
        }
    }

    // --- mirrors: panels of their own, so a mesh each ---------------------------
    const mirrors = [];
    for (const [key, side] of [['Mirror Left', 1], ['Mirror Right', -1]]) {
        const id = idOf(key);
        if (id == null) { continue; }
        const shape = new THREE.Shape();
        const mw = 0.22, mh = 0.13;
        shape.moveTo(-mw / 2, -mh / 2);
        shape.lineTo(mw / 2, -mh * 0.35);
        shape.quadraticCurveTo(mw / 2 + 0.02, mh / 2, mw / 2 - 0.04, mh / 2);
        shape.lineTo(-mw / 2 + 0.02, mh / 2);
        shape.quadraticCurveTo(-mw / 2 - 0.01, mh / 2, -mw / 2, -mh / 2);
        const g = new THREE.ExtrudeGeometry(shape, { depth: 0.13, bevelEnabled: true, bevelThickness: 0.025, bevelSize: 0.02, bevelSegments: 3, curveSegments: 8 });
        g.translate(0, 0, side > 0 ? 0 : -0.13);
        const mat = new THREE.MeshPhysicalMaterial({ color: PAINT, roughness: 0.38, metalness: 0.08, clearcoat: 1, clearcoatRoughness: 0.06 });
        const m = new THREE.Mesh(g, mat);
        const [mx, my] = P.mirror;
        const sideHalf = (halfAt(mx) * 0.86) + 0.04;
        m.position.set(wx(mx) + 0.02, wy(my) - 0.02, side * sideHalf);
        m.userData = { panelId: id, key };
        // The arm back to the door.
        const arm = new THREE.BoxGeometry(0.08, 0.035, 0.1);
        arm.translate(0.04, -0.03, side > 0 ? -0.02 : 0.02);
        m.add(new THREE.Mesh(arm, darkMat));
        car.add(m);
        mirrors.push(m);
        disposables.push(g, mat, arm);
    }

    // --- light ------------------------------------------------------------------
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 1.05;
    box.appendChild(renderer.domElement);

    // A studio for the paint to reflect: a bright sky, a grey floor, and a
    // few soft boxes overhead and to the sides.
    const pmrem = new THREE.PMREMGenerator(renderer);
    const studio = new THREE.Scene();
    const skyGeo = new THREE.SphereGeometry(40, 32, 16);
    const colours = [];
    const sp = skyGeo.attributes.position;
    for (let i = 0; i < sp.count; i++) {
        const t = sp.getY(i) / 40;
        const c = t > 0 ? new THREE.Color(0.75, 0.8, 0.86).lerp(new THREE.Color(1, 1, 1), t) : new THREE.Color(0.5, 0.52, 0.56).lerp(new THREE.Color(0.22, 0.23, 0.25), -t);
        colours.push(c.r, c.g, c.b);
    }
    skyGeo.setAttribute('color', new THREE.Float32BufferAttribute(colours, 3));
    studio.add(new THREE.Mesh(skyGeo, new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.BackSide })));
    const softbox = (w, h, x, y, z, lookY, power) => {
        const m = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ color: new THREE.Color(power, power, power), side: THREE.DoubleSide }));
        m.position.set(x, y, z);
        m.lookAt(0, lookY, 0);
        studio.add(m);
    };
    softbox(14, 4, 0, 14, 0, 0, 3);
    softbox(10, 2.5, -6, 6, 12, 1, 2);
    softbox(10, 2.5, 6, 6, -12, 1, 2);
    softbox(6, 3, -16, 5, 0, 1, 1.6);
    const envMap = pmrem.fromScene(studio, 0.03).texture;
    scene.environment = envMap;
    studio.traverse(o => { if (o.geometry) { o.geometry.dispose(); o.material.dispose(); } });
    pmrem.dispose();

    const sun = new THREE.DirectionalLight(0xffffff, 1.1);
    sun.position.set(-4, 9, 5);
    scene.add(sun);
    scene.add(new THREE.HemisphereLight(0xffffff, 0x8d939c, 0.35));

    // A soft shadow under the car.
    const sh = document.createElement('canvas');
    sh.width = sh.height = 128;
    const sctx = sh.getContext('2d');
    const grad = sctx.createRadialGradient(64, 64, 8, 64, 64, 64);
    grad.addColorStop(0, 'rgba(0,0,0,.5)'); grad.addColorStop(0.55, 'rgba(0,0,0,.28)'); grad.addColorStop(1, 'rgba(0,0,0,0)');
    sctx.fillStyle = grad; sctx.fillRect(0, 0, 128, 128);
    const shadowTex = new THREE.CanvasTexture(sh);
    const L = (P.rear - P.front) / 100;
    const shadow = new THREE.Mesh(new THREE.PlaneGeometry(L * 1.22, W / 100 * 2.9),
        new THREE.MeshBasicMaterial({ map: shadowTex, transparent: true, depthWrite: false }));
    shadow.rotation.x = -Math.PI / 2;
    shadow.position.set(wx((P.front + P.rear) / 2), 0.003, 0);
    scene.add(shadow);
    disposables.push(shadowTex, shadow.geometry, shadow.material, envMap);

    // --- hint and name tip ---------------------------------------------------------
    const hint = document.createElement('div');
    hint.className = 'car3d-hint';
    hint.textContent = 'Drag to turn · scroll or pinch to zoom · tap a panel';
    box.appendChild(hint);
    const tip = document.createElement('div');
    tip.className = 'car3d-tip';
    tip.hidden = true;
    box.appendChild(tip);

    // --- camera, framed on this car's size --------------------------------------------
    const roofH = wy(P.roof);
    const dist = Math.max(6.2, L * 1.55);
    const camera = new THREE.PerspectiveCamera(30, 1, 0.1, 100);
    const target = new THREE.Vector3(wx((P.front + P.rear) / 2), roofH * 0.42, 0);
    camera.position.copy(target).add(new THREE.Vector3(-0.62, 0.3, 0.72).normalize().multiplyScalar(dist));

    const controls = new OrbitControls(camera, renderer.domElement);
    controls.target.copy(target);
    controls.enableDamping = true;
    controls.enablePan = false;
    controls.minDistance = dist * 0.55;
    controls.maxDistance = dist * 1.7;
    controls.maxPolarAngle = Math.PI / 2 - 0.04;
    controls.addEventListener('change', wake);

    // --- colour -------------------------------------------------------------------
    let repaintQueued = false;
    function repaint() {
        if (repaintQueued) { return; }
        repaintQueued = true;
        requestAnimationFrame(() => { repaintQueued = false; paint(); wake(); });
    }
    function mirrorColour(m) {
        const tone = tones[m.userData.panelId];
        let c = PAINT;
        if (tone && tone !== 'NotRecorded' && tone !== 'NotApplicable') { c = mix((palette[tone] || palette.NotRecorded).stroke, '#ffffff', 0.3); }
        else if (tone === 'NotApplicable') { c = mix(PAINT, '#9aa2ae', 0.35); }
        m.material.color.set(c);
        m.material.emissive.setHex(m.userData.panelId === hoverId ? 0x333333 : 0x000000);
    }
    mirrors.forEach(mirrorColour);
    function setTone(id, tone) {
        tones[id] = tone;
        mirrors.forEach(mirrorColour);
        repaint();
    }

    // --- picking ------------------------------------------------------------------
    const ray = new THREE.Raycaster();
    const pointer = new THREE.Vector2();
    const solids = [body, ...mirrors];
    let downAt = null;

    function hit(e) {
        const r = renderer.domElement.getBoundingClientRect();
        pointer.x = ((e.clientX - r.left) / r.width) * 2 - 1;
        pointer.y = -((e.clientY - r.top) / r.height) * 2 + 1;
        ray.setFromCamera(pointer, camera);
        // The nearest surface: a panel on the far side is behind the body.
        const found = ray.intersectObjects(solids, false)[0];
        if (!found) { return null; }
        if (found.object.userData.panelId != null) { return { id: found.object.userData.panelId, key: found.object.userData.key }; }
        const p = found.uv && pieceAt(found.uv);
        return p && p.id != null ? { id: p.id, key: p.key } : null;
    }

    function highlight(h, e) {
        const id = h ? h.id : null;
        if (id === hoverId) {
            if (h && e) { placeTip(e); }
            return;
        }
        hoverId = id;
        if (h) {
            tip.textContent = names[h.id] || h.key;
            tip.hidden = false;
            if (e) { placeTip(e); }
        } else {
            tip.hidden = true;
        }
        mirrors.forEach(mirrorColour);
        renderer.domElement.style.cursor = h ? 'pointer' : 'grab';
        repaint();
    }
    function placeTip(e) {
        const r = box.getBoundingClientRect();
        tip.style.left = (e.clientX - r.left) + 'px';
        tip.style.top = (e.clientY - r.top) + 'px';
    }

    renderer.domElement.addEventListener('pointermove', e => {
        if (e.pointerType === 'mouse' && e.buttons === 0) { highlight(hit(e), e); }
    });
    renderer.domElement.addEventListener('pointerleave', () => highlight(null));
    renderer.domElement.addEventListener('pointerdown', e => { downAt = { x: e.clientX, y: e.clientY }; });
    renderer.domElement.addEventListener('pointerup', e => {
        // A drag turns the car; only a tap picks.
        if (!downAt || Math.hypot(e.clientX - downAt.x, e.clientY - downAt.y) > 6) { downAt = null; return; }
        downAt = null;
        const h = hit(e);
        if (h) { onPick(h.id, e.clientX, e.clientY); }
    });

    // --- drawing: only while something moves ------------------------------------------
    function size() {
        const w = box.clientWidth, h = box.clientHeight;
        if (!w || !h) { return; }
        renderer.setSize(w, h, false);
        renderer.domElement.style.width = w + 'px';
        renderer.domElement.style.height = h + 'px';
        camera.aspect = w / h;
        // A narrow phone screen: step back so the whole car fits across it.
        camera.fov = w / h < 1.2 ? 30 * Math.min(1.7, 1.2 / (w / h)) : 30;
        camera.updateProjectionMatrix();
    }
    function frame() {
        if (gone) { running = false; return; }
        const moved = controls.update();
        renderer.render(scene, camera);
        idle = moved ? 0 : idle + 1;
        if (idle > 30 || !box.offsetParent) { running = false; return; }
        requestAnimationFrame(frame);
    }
    function wake() {
        if (gone) { return; }
        if (running) { idle = 0; return; }
        running = true;
        idle = 0;
        requestAnimationFrame(frame);
    }
    const observer = new ResizeObserver(() => { size(); wake(); });
    observer.observe(box);
    size();
    wake();

    // Letting go of the car when it is redrawn in another body style: a
    // browser allows only a handful of live 3D canvases.
    function dispose() {
        gone = true;
        observer.disconnect();
        controls.dispose();
        disposables.forEach(d => d.dispose && d.dispose());
        renderer.dispose();
        renderer.forceContextLoss();
        box.innerHTML = '';
    }

    return { setTone, wake, dispose };
}
