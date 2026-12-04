// The walkaround car in 3D. Built from the same outlines as the 2D drawing
// (ChecklistDiagram.ProfileJson), for the vehicle's body style - sedan,
// SUV, van, pickup and so on: the side-view body and cabin are extruded
// across the car's width, and each side panel is laid on both flanks, so a
// door here is exactly the door on the drawing. Tapping a panel opens the
// same picker; the colours come from the same rows.
import * as THREE from '../lib/three/three.module.min.js';
import { OrbitControls } from '../lib/three/OrbitControls.js';

// Drawing units are pixels in a 1000 x 560 box; 100 px is one unit here.
// Side view: x along the car (front at the left), y up from the ground at 292.
const GROUND = 292;
const wx = x => (x - 500) / 100;
const wy = y => (GROUND - y) / 100;

const BODY_HALF = 0.92;     // half the body's width
let CABIN_HALF = 0.74;      // half the glass house's width: wider on an SUV or van, set from the profile

// Glass gets a glassy finish; everything else is paint, plastic or lens.
const isGlass = key => /WS$|Window|Sunroof/.test(key);
const isLight = key => /light/i.test(key);

function shapeFrom(points) {
    const s = new THREE.Shape();
    s.moveTo(wx(points[0]), wy(points[1]));
    for (let i = 2; i < points.length; i += 2) { s.lineTo(wx(points[i]), wy(points[i + 1])); }
    s.closePath();
    return s;
}

// The body outline, with wheel arches cut into its bottom edge.
function bodyShape(points, wheels) {
    const s = new THREE.Shape();
    s.moveTo(wx(points[0]), wy(points[1]));
    for (let i = 2; i < points.length; i += 2) { s.lineTo(wx(points[i]), wy(points[i + 1])); }
    const bottom = 245, r = 47;
    for (const cx of [wheels[1], wheels[0]]) {   // rear arch first: we are walking back to the front
        s.lineTo(wx(cx + r), wy(bottom));
        for (let a = 0; a <= 180; a += 10) {
            const rad = a * Math.PI / 180;
            s.lineTo(wx(cx + r * Math.cos(rad)), wy(250 - r * Math.sin(rad)));
        }
        s.lineTo(wx(cx - r), wy(bottom));
    }
    s.closePath();
    return s;
}

function extrude(shape, half, bevel) {
    const g = new THREE.ExtrudeGeometry(shape, {
        depth: half * 2 - bevel * 2, bevelEnabled: bevel > 0,
        bevelThickness: bevel, bevelSize: bevel, bevelSegments: 4, curveSegments: 8
    });
    g.translate(0, 0, -(half - bevel));
    return g;
}

// A four-cornered pane between two points of the side outline, across the cabin.
function slantPane(a, b, outward, half) {
    const g = new THREE.BufferGeometry();
    const h = half != null ? half : CABIN_HALF - 0.04;
    const ax = wx(a[0]) + outward[0], ay = wy(a[1]) + outward[1];
    const bx = wx(b[0]) + outward[0], by = wy(b[1]) + outward[1];
    const v = new Float32Array([ax, ay, -h, ax, ay, h, bx, by, h, bx, by, -h]);
    g.setAttribute('position', new THREE.BufferAttribute(v, 3));
    g.setIndex([0, 1, 2, 0, 2, 3]);
    g.computeVertexNormals();
    return g;
}

export function mount(box, opts) {
    const { profile, palette, keyPanels, names, tones, onPick } = opts;
    CABIN_HALF = profile.cabinHalf || 0.74;
    const wheels = profile.wheels || [220, 770];
    box.innerHTML = '';
    let running = false, idle = 0;   // the draw loop's state; see wake()

    const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    box.appendChild(renderer.domElement);

    const hint = document.createElement('div');
    hint.className = 'car3d-hint';
    hint.textContent = 'Drag to turn · scroll or pinch to zoom · tap a panel';
    box.appendChild(hint);
    const tip = document.createElement('div');
    tip.className = 'car3d-tip';
    tip.hidden = true;
    box.appendChild(tip);

    const scene = new THREE.Scene();
    const camera = new THREE.PerspectiveCamera(34, 1, 0.1, 100);
    camera.position.set(-6.2, 3.4, 6.4);

    scene.add(new THREE.HemisphereLight(0xffffff, 0xb9c0cc, 1.6));
    const sun = new THREE.DirectionalLight(0xffffff, 1.6);
    sun.position.set(-4, 8, 5);
    scene.add(sun);
    const fill = new THREE.DirectionalLight(0xffffff, 0.6);
    fill.position.set(5, 3, -6);
    scene.add(fill);

    const car = new THREE.Group();
    scene.add(car);

    // Body and cabin.
    const paintMat = new THREE.MeshStandardMaterial({ color: 0xe4e7ec, roughness: 0.45, metalness: 0.15 });
    car.add(new THREE.Mesh(extrude(bodyShape(profile.body, wheels), BODY_HALF, 0.08), paintMat));
    const cabinMat = new THREE.MeshStandardMaterial({ color: 0xd3d8df, roughness: 0.5, metalness: 0.1 });
    car.add(new THREE.Mesh(extrude(shapeFrom(profile.cabin), CABIN_HALF, 0.04), cabinMat));

    // Wheels.
    const tyreMat = new THREE.MeshStandardMaterial({ color: 0x24272d, roughness: 0.9 });
    const hubMat = new THREE.MeshStandardMaterial({ color: 0xc7ccd4, roughness: 0.3, metalness: 0.6 });
    for (const cx of wheels) {
        for (const side of [-1, 1]) {
            const tyre = new THREE.Mesh(new THREE.CylinderGeometry(0.41, 0.41, 0.3, 32), tyreMat);
            tyre.rotation.x = Math.PI / 2;
            tyre.position.set(wx(cx), wy(250), side * (BODY_HALF - 0.12));
            car.add(tyre);
            const hub = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.2, 0.32, 24), hubMat);
            hub.rotation.x = Math.PI / 2;
            hub.position.copy(tyre.position);
            car.add(hub);
        }
    }

    // Shadow on the floor.
    const shadow = new THREE.Mesh(
        new THREE.CircleGeometry(1, 48),
        new THREE.MeshBasicMaterial({ color: 0x000000, transparent: true, opacity: 0.12 }));
    shadow.rotation.x = -Math.PI / 2;
    shadow.scale.set((profile.rear - profile.front) / 100 * 0.57, 1.3, 1);
    shadow.position.set(wx((profile.front + profile.rear) / 2), 0.002, 0);
    scene.add(shadow);

    // Panels: one material per panel, shared by both flanks.
    const panelMeshes = [];
    const materials = {};
    function materialFor(id, key) {
        if (!materials[id]) {
            materials[id] = new THREE.MeshStandardMaterial({
                side: THREE.DoubleSide, roughness: isGlass(key) || isLight(key) ? 0.15 : 0.45,
                metalness: isGlass(key) ? 0.3 : 0.1, polygonOffset: true, polygonOffsetFactor: -2
            });
            materials[id].userData.key = key;
        }
        return materials[id];
    }
    function addPanel(geometry, key, fallback) {
        // The panel's own record, or the both-sides one it falls back to.
        const id = keyPanels[key] != null ? keyPanels[key] : (fallback ? keyPanels[fallback] : null);
        if (id == null) { return; }                 // no such panel in the catalogue
        const mesh = new THREE.Mesh(geometry, materialFor(id, key));
        mesh.userData = { panelId: id, key: key };
        car.add(mesh);
        panelMeshes.push(mesh);
        const edges = new THREE.LineSegments(new THREE.EdgesGeometry(geometry),
            new THREE.LineBasicMaterial({ color: 0x3b4250 }));
        edges.position.copy(mesh.position);
        edges.rotation.copy(mesh.rotation);
        car.add(edges);
        return mesh;
    }

    // Each side's panels on its own flank. The car faces -x, so its left
    // side is +z - the side the camera starts on - and its right side -z.
    for (const p of profile.panels) {
        const onCabin = isGlass(p.key);
        const z = (onCabin ? CABIN_HALF : BODY_HALF) + 0.012;
        const g = new THREE.ShapeGeometry(shapeFrom(p.points));
        g.translate(0, 0, (p.side === 'left' ? 1 : -1) * z);
        addPanel(g, p.key, p.fallback);
    }

    // A flat panel standing across the front or back of the car, at x.
    function facePane(x, y0, y1, z0, z1) {
        const g = new THREE.BufferGeometry();
        const v = new Float32Array([x, wy(y0), z0, x, wy(y0), z1, x, wy(y1), z1, x, wy(y1), z0]);
        g.setAttribute('position', new THREE.BufferAttribute(v, 3));
        g.setIndex([0, 1, 2, 0, 2, 3]);
        g.computeVertexNormals();
        return g;
    }
    const front = wx(profile.front) - 0.095, rear = wx(profile.rear) + 0.095;
    const hl = profile.headlightY, tl = profile.tailLightY;
    addPanel(facePane(front, profile.bumperY[0], 245, -0.86, 0.86), 'Front Bumper');
    addPanel(facePane(rear, 216, 245, -0.86, 0.86), 'Rear Bumper');
    addPanel(facePane(front, hl[0], hl[1], -0.84, -0.42), 'Headlight Right');
    addPanel(facePane(front, hl[0], hl[1], 0.42, 0.84), 'Headlight Left');
    addPanel(facePane(rear, tl[0], tl[1], -0.84, -0.46), 'Tail Light Right');
    addPanel(facePane(rear, tl[0], tl[1], 0.46, 0.84), 'Tail Light Left');

    // Mirrors: a small block out from each door, at the foot of the windshield.
    for (const [key, side] of [['Mirror Left', 1], ['Mirror Right', -1]]) {
        const g = new THREE.BoxGeometry(0.26, 0.15, 0.2);
        g.translate(wx(profile.mirror[0]), wy(profile.mirror[1]), side * (BODY_HALF + 0.1));
        addPanel(g, key);
    }

    // Windshield and rear windshield: the cabin's slanted faces.
    const c = profile.cabin;   // [wsBaseX, wsBaseY, roofFrontX, roofY, roofRearX, roofY, rearBaseX, rearBaseY]
    const lerp = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t];
    const wsBase = [c[0], c[1]], wsTop = [c[2], c[3]], rwTop = [c[4], c[5]], rwBase = [c[6], c[7]];
    // Lifted off the cabin square to the glass, clear of its rounded edge -
    // an upright van windshield needs it as much as a raked sedan one.
    const outOf = (from, to) => {
        const dx = wx(to[0]) - wx(from[0]), dy = wy(to[1]) - wy(from[1]), len = Math.hypot(dx, dy) || 1;
        return [-dy / len * 0.05, dx / len * 0.05];
    };
    addPanel(slantPane(lerp(wsBase, wsTop, 0.06), lerp(wsBase, wsTop, 0.94), outOf(wsBase, wsTop)), 'Front WS');
    addPanel(slantPane(lerp(rwTop, rwBase, 0.06), lerp(rwTop, rwBase, 0.94), outOf(rwTop, rwBase)), 'Rear WS');

    // Hood, roof and trunk. The trunk is whatever closes the back: a boot
    // lid on a sedan, the tailgate of a hatch, SUV or van, a pickup's bed.
    const h = profile.hood, t = profile.trunk;
    addPanel(slantPane([h[0], h[1]], [h[2], h[3]], [0, 0.085], BODY_HALF - 0.06), 'Hood');
    // An upright tailgate sits between the tail lights.
    addPanel(slantPane(t.a, t.b, t.out, t.out[0] ? 0.42 : BODY_HALF - 0.06), 'Trunk');
    addPanel(slantPane(lerp(wsTop, rwTop, 0.04), lerp(wsTop, rwTop, 0.96), [0, 0.042]), 'Roof');

    // Sunroof, laid on the roof. Its top-view outline is x along the car,
    // y across it about the centre line at 430.
    if (profile.sunroof) {
        const s = profile.sunroof;
        const shape = new THREE.Shape();
        shape.moveTo(wx(s[0]), (s[1] - 430) / 100);
        for (let i = 2; i < s.length; i += 2) { shape.lineTo(wx(s[i]), (s[i + 1] - 430) / 100); }
        shape.closePath();
        const g = new THREE.ShapeGeometry(shape);
        g.rotateX(Math.PI / 2);
        g.translate(0, wy(profile.roofY) + 0.055, 0);
        addPanel(g, 'Sunroof');
    }

    // --- colour ---------------------------------------------------------------
    const base = { glass: 0x56657a, body: 0xd3d8df, light: 0xf5f7fa };
    function colourOf(tone, key) {
        if (!tone || tone === 'NotRecorded') { return isGlass(key) ? base.glass : isLight(key) ? base.light : base.body; }
        if (tone === 'NotApplicable') { return 0xb8bec8; }
        return new THREE.Color((palette[tone] || palette.NotRecorded).stroke).getHex();
    }
    function setTone(id, tone) {
        const m = materials[id];
        if (!m) { return; }
        m.color.setHex(colourOf(tone, m.userData.key));
        m.transparent = tone === 'NotApplicable';
        m.opacity = tone === 'NotApplicable' ? 0.55 : 1;
        m.needsUpdate = true;
        tones[id] = tone;
        wake();
    }
    Object.keys(materials).forEach(id => setTone(id, tones[id]));

    // Everything a tap can land on: the panels and the body they sit on.
    const solids = car.children.filter(o => o.isMesh);

    // --- camera and controls ----------------------------------------------
    const controls = new OrbitControls(camera, renderer.domElement);
    controls.target.set(0, 1.0, 0);
    controls.enableDamping = true;
    controls.enablePan = false;
    controls.minDistance = 5;
    controls.maxDistance = 14;
    controls.maxPolarAngle = Math.PI / 2 - 0.04;
    controls.addEventListener('change', wake);

    // --- picking ------------------------------------------------------------
    const ray = new THREE.Raycaster();
    const pointer = new THREE.Vector2();
    let hovered = null, downAt = null;

    function hit(e) {
        const r = renderer.domElement.getBoundingClientRect();
        pointer.x = ((e.clientX - r.left) / r.width) * 2 - 1;
        pointer.y = -((e.clientY - r.top) / r.height) * 2 + 1;
        ray.setFromCamera(pointer, camera);
        // The nearest surface the tap lands on, body included: a panel on the
        // far side of the car is behind the body, and must not be picked
        // through it.
        const found = ray.intersectObjects(solids, false)[0];
        return found && found.object.userData.panelId != null ? found.object : null;
    }

    function highlight(mesh, e) {
        if (hovered === mesh) {
            if (mesh && e) { placeTip(e); }
            return;
        }
        if (hovered) { hovered.material.emissive.setHex(0x000000); }
        hovered = mesh;
        if (mesh) {
            mesh.material.emissive.setHex(0x333333);
            tip.textContent = names[mesh.userData.panelId] || mesh.userData.key;
            tip.hidden = false;
            if (e) { placeTip(e); }
        } else {
            tip.hidden = true;
        }
        renderer.domElement.style.cursor = mesh ? 'pointer' : 'grab';
        wake();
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
        const mesh = hit(e);
        if (mesh) { onPick(mesh.userData.panelId, e.clientX, e.clientY); }
    });

    // --- drawing: only while something moves --------------------------------
    function size() {
        const w = box.clientWidth, h = box.clientHeight;
        if (!w || !h) { return; }
        renderer.setSize(w, h, false);
        renderer.domElement.style.width = w + 'px';
        renderer.domElement.style.height = h + 'px';
        camera.aspect = w / h;
        camera.updateProjectionMatrix();
    }
    function frame() {
        const moved = controls.update();
        renderer.render(scene, camera);
        idle = moved ? 0 : idle + 1;
        if (idle > 30 || !box.offsetParent) { running = false; return; }
        requestAnimationFrame(frame);
    }
    function wake() {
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
        observer.disconnect();
        controls.dispose();
        renderer.dispose();
        renderer.forceContextLoss();
        box.innerHTML = '';
    }

    return { setTone, wake, dispose };
}
