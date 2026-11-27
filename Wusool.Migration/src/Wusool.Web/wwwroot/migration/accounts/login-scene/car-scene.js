(() => {
  const scene = document.getElementById('driveway');
  const car = scene.querySelector('.car');
  const gate = scene.querySelector('.gate');
  const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
  const stops = { parked: 0, approach: .24, barrier: .76, inside: 1 };
  const fallbackRoad = [
    [[46, 90], [55, 82], [75, 77], [80, 63.4]],
    [[80, 63.4], [82, 58], [82.4, 56], [84, 54.1]]
  ];
  let position = 0;
  let barrier = 0;
  let activeMotion;
  let renderCar = () => {};
  let travelTime = (from, to) => 500 + 2600 * Math.abs(to - from);

  function roadPose(progress) {
    const passing = progress > stops.barrier;
    const points = fallbackRoad[passing ? 1 : 0];
    const t = passing ? (progress - stops.barrier) / (1 - stops.barrier) : progress / stops.barrier;
    const u = 1 - t;
    const weights = [u ** 3, 3 * u ** 2 * t, 3 * u * t ** 2, t ** 3];
    const [x, y] = [0, 1].map(axis => points.reduce((value, point, index) => value + point[axis] * weights[index], 0));
    const scale = .18 + .82 * ((y - 54.1) / (90 - 54.1)) ** .88;
    return { x, y, scale };
  }

  function showCar(next) {
    const { x, y, scale } = roadPose(next);
    position = next;
    const inTunnel = Math.max(0, (next - .87) / .13);
    car.style.left = x + '%';
    car.style.top = y + '%';
    car.style.setProperty('--car-scale', scale);
    car.style.setProperty('--car-opacity', 1 - inTunnel ** 2);
    car.style.setProperty('--car-brightness', 1 - inTunnel * .48);
    car.style.setProperty('--brake-glow', .24 + .66 * Math.min(1, Math.max(0, (next - .54) / .22)));
    renderCar();
  }

  function showGate(opening) {
    barrier = opening;
    gate.style.setProperty('--bar-angle', (-4 + opening * 84) + 'deg');
  }

  function tween(from, to, duration, update, ease) {
    let frame;
    let done;
    const finished = new Promise(resolve => { done = resolve; });
    if (from === to || reducedMotion.matches) {
      update(to);
      done(true);
    } else {
      const start = performance.now();
      function tick(now) {
        const progress = Math.min(1, Math.max(0, (now - start) / duration));
        update(progress === 1 ? to : from + (to - from) * ease(progress));
        if (progress < 1) frame = requestAnimationFrame(tick);
        else done(true);
      }
      frame = requestAnimationFrame(tick);
    }
    return { finished, cancel() { cancelAnimationFrame(frame); done(false); } };
  }

  const easeInOut = t => t * t * (3 - 2 * t);
  function playMotion(from, to, duration, update, ease) {
    activeMotion?.cancel();
    activeMotion = tween(from, to, duration, update, ease);
    return activeMotion.finished;
  }
  window.wusoolDriveway = {
    driveTo(stop) {
      const target = stops[stop];
      const isEntry = stop === 'inside';
      const ease = isEntry ? (t => t * t * (2 - t)) : easeInOut;
      const duration = travelTime(position, target);
      return playMotion(position, target, duration, showCar, ease);
    },
    scan() {
      const display = value => gate.style.setProperty('--read-progress', value);
      display(0);
      return playMotion(0, 1, 820, display, t => t);
    },
    setGate(open) {
      return playMotion(barrier, Number(open), open ? 870 : 760, showGate, easeInOut);
    },
    takeControl() {
      activeMotion?.cancel();
      if (barrier > 0 || position > stops.barrier) {
        this.reset();
        return 'idle';
      }
      if (position >= stops.approach) return 'waiting';
      return position > 0 ? 'ready' : 'idle';
    },
    reset() {
      activeMotion?.cancel();
      showCar(stops.parked);
      showGate(0);
    }
  };

  const THREE = window.WusoolThree;
  if (!THREE || !window.WusoolSUV) return;

  function buildDrivePath(camera, bounds, scale, rearAxle) {
    // Measurements are image percentages at asphalt height, with the route following the rear axle.
    function groundAt(x, y) {
      const ray = new THREE.Vector3(x / 50 - 1, 1 - y / 50, .5).unproject(camera).sub(camera.position);
      return camera.position.clone().addScaledVector(ray, -camera.position.y / ray.y);
    }
    const points = [[46, 90], [54, 83.1], [66, 76.5], [75.4, 69.3], [80.5, 62.4], [81.9, 57.6], [84, 54.1]];
    const curve = new THREE.CatmullRomCurve3(points.map(([x, y]) => groundAt(x, y)));
    curve.arcLengthDivisions = 480;
    const length = curve.getLength();
    const gateLeft = groundAt(72.6, 58.45);
    const gateRight = groundAt(93.1, 57);
    const gateAxis = gateRight.clone().sub(gateLeft);
    const gateNormal = new THREE.Vector3(-gateAxis.z, 0, gateAxis.x).normalize();
    if (gateNormal.dot(curve.points[0].clone().sub(gateLeft)) < 0) gateNormal.negate();
    const front = (bounds.max.z + rearAxle) * scale;
    const rear = (bounds.min.z + rearAxle) * scale;
    const halfWidth = Math.max(-bounds.min.x, bounds.max.x) * scale;
    const stoppingGap = 1.7;

    function clearance(t, bumper, side) {
      const direction = curve.getTangentAt(t);
      const edge = new THREE.Vector3(-direction.z, 0, direction.x);
      const offset = curve.getPointAt(t).sub(gateLeft).addScaledVector(direction, bumper);
      return offset.dot(gateNormal) + side * Math.abs(edge.dot(gateNormal)) * halfWidth;
    }

    // Stop at the closest front corner and leave a buffer across the entire bumper.
    let near = 0;
    let far = 1;
    for (let iteration = 0; iteration < 22; iteration++) {
      const fraction = (near + far) / 2;
      if (clearance(fraction, front, -1) >= stoppingGap) near = fraction;
      else far = fraction;
    }
    const stop = near;
    const rearClearance = clearance(1, rear, 1);
    return { curve, length, stop, rearClearance };
  }

  async function mountRenderer() {
    let renderer;
    try {
      renderer = new THREE.WebGLRenderer({ alpha: true, antialias: false, powerPreference: 'high-performance' });
      renderer.setClearColor(0x000000, 0);
      renderer.toneMapping = THREE.ACESFilmicToneMapping;
      renderer.toneMappingExposure = .95;
      renderer.shadowMap.enabled = true;
      renderer.shadowMap.type = THREE.PCFSoftShadowMap;

      const world = new THREE.Scene();
      const camera = new THREE.PerspectiveCamera(52, 1, .15, 100);
      camera.position.set(0, 3.95, 0);
      camera.rotation.x = -.103;
      camera.updateMatrixWorld();

      const pmrem = new THREE.PMREMGenerator(renderer);
      const room = new THREE.RoomEnvironment();
      world.environment = pmrem.fromScene(room, .027).texture;
      world.environmentIntensity = .48;
      room.dispose();
      pmrem.dispose();
      world.add(new THREE.HemisphereLight(0x9bbcff, 0x4b3b31, .92));

      const canopy = new THREE.DirectionalLight(0xffba7e, 2.45);
      canopy.castShadow = true;
      canopy.shadow.mapSize.set(512, 512);
      Object.assign(canopy.shadow.camera, { left: -4.8, right: 4.8, top: 4.8, bottom: -4.8, near: .1, far: 20 });
      canopy.shadow.camera.updateProjectionMatrix();
      canopy.shadow.bias = -.00013;
      canopy.shadow.normalBias = .024;
      world.add(canopy, canopy.target);

      const asphalt = new THREE.Mesh(new THREE.PlaneGeometry(80, 80), new THREE.ShadowMaterial({ color: 0x08090c, opacity: .25 }));
      asphalt.rotation.x = -Math.PI / 2;
      asphalt.receiveShadow = true;
      world.add(asphalt);

      const loader = new THREE.GLTFLoader(); // model is pre-decompressed: no WebAssembly decoder needed
      const buffer = Uint8Array.from(atob(window.WusoolSUV), char => char.charCodeAt(0)).buffer;
      const { scene: model } = await loader.parseAsync(buffer, '');
      const vehicle = new THREE.Group();
      const scale = .79;
      const rearAxle = 1.365;
      const wheelbase = 2.75 * scale;
      const wheelRadius = .355 * scale;
      const brakeMaterials = new Set();
      model.traverse(object => {
        if (!object.isMesh) return;
        object.castShadow = !object.name.startsWith('glass');
        const material = object.material;
        const name = material.name;
        if (name === 'paint_body' || name === 'paint') {
          material.color.set(0x173733);
          material.metalness = .63;
          material.roughness = .26;
        }
        if (name === 'glass') {
          material.color.set(0x1e323d);
          material.transmission = 0;
          material.metalness = .52;
          material.roughness = .18;
        }
        if (name === 'light_rear_body' || name === 'light_rear') {
          material.emissive.set(0xff2311);
          brakeMaterials.add(material);
        }
      });
      const bounds = new THREE.Box3().setFromObject(model);
      // The route follows the rear axle. Offset the body so the front wheels trace the turn.
      model.position.set(0, -bounds.min.y, rearAxle);
      vehicle.scale.setScalar(scale);
      vehicle.add(model);

      const wheels = ['FL', 'FR', 'RL', 'RR'].map((corner, index) => {
        const wheel = model.getObjectByName('wheel_' + corner);
        const pivot = new THREE.Group();
        pivot.position.copy(wheel.position);
        wheel.parent.add(pivot);
        pivot.add(wheel);
        wheel.position.set(0, 0, 0);
        return { pivot, axle: wheel.children[0], front: index < 2, direction: index % 2 ? -1 : 1 };
      });

      const patch = document.createElement('canvas');
      patch.width = patch.height = 128;
      const brush = patch.getContext('2d');
      const feather = brush.createRadialGradient(64, 64, 12, 64, 64, 62);
      feather.addColorStop(0, '#010207c9');
      feather.addColorStop(.5, '#05070a66');
      feather.addColorStop(1, '#05070a00');
      brush.fillStyle = feather;
      brush.fillRect(0, 0, 128, 128);
      const contact = new THREE.Mesh(new THREE.PlaneGeometry(2.85, 5.2), new THREE.MeshBasicMaterial({
        map: new THREE.CanvasTexture(patch), transparent: true, depthWrite: false, toneMapped: false
      }));
      contact.rotation.x = -Math.PI / 2;
      contact.position.set(0, .006, rearAxle);
      vehicle.add(contact);

      // Two overlapping headlight footprints, feathered along the asphalt in vehicle space.
      const lightMap = document.createElement('canvas');
      lightMap.width = 192;
      lightMap.height = 256;
      const beam = lightMap.getContext('2d');
      for (const x of [66, 126]) {
        beam.save();
        beam.translate(x, 124);
        beam.rotate(x < 96 ? .07 : -.07);
        beam.scale(46, 119);
        const light = beam.createRadialGradient(0, 0, .03, 0, 0, 1);
        light.addColorStop(0, '#ffefc9a8');
        light.addColorStop(.55, '#ffdea278');
        light.addColorStop(1, '#ffe4af00');
        beam.fillStyle = light;
        beam.fillRect(-1, -1, 2, 2);
        beam.restore();
      }
      const headlightMaterial = new THREE.MeshBasicMaterial({
        map: new THREE.CanvasTexture(lightMap), transparent: true, opacity: .32, depthWrite: false, toneMapped: false
      });
      const headlights = new THREE.Mesh(new THREE.PlaneGeometry(5.6, 7.8), headlightMaterial);
      headlights.rotation.x = -Math.PI / 2;
      headlights.position.set(0, .012, rearAxle + bounds.max.z + 3.6);
      vehicle.add(headlights);
      world.add(vehicle);

      const { curve, length, stop, rearClearance } = buildDrivePath(camera, bounds, scale, rearAxle);
      if (rearClearance > -.82) throw new Error('The vehicle must clear the barrier before it lowers.');
      function fractionAt(progress) {
        return progress <= stops.barrier
          ? stop * progress / stops.barrier
          : stop + (1 - stop) * (progress - stops.barrier) / (1 - stops.barrier);
      }
      const distanceAt = progress => length * fractionAt(progress);
      travelTime = (from, to) => 450 + 270 * Math.abs(distanceAt(to) - distanceAt(from));
      const canvas = renderer.domElement;
      canvas.className = 'vehicle-stage';
      canvas.style.display = '';
      canvas.setAttribute('aria-hidden', 'true');
      scene.prepend(canvas);

      const canopyOffset = new THREE.Vector3(-3.8, 6.4, -1.7);
      function draw() {
        if (document.hidden) return;
        const u = fractionAt(position);
        curve.getPointAt(u, vehicle.position);
        const heading = curve.getTangentAt(u);
        vehicle.rotation.y = Math.atan2(heading.x, heading.z);

        const a = curve.getTangentAt(Math.max(0, u - .025));
        const b = curve.getTangentAt(Math.min(1, u + .025));
        const turn = Math.atan2(a.z * b.x - a.x * b.z, a.x * b.x + a.z * b.z);
        const steering = Math.min(.37, Math.max(-.37, Math.atan(turn * wheelbase / (length * .05))));
        const distance = distanceAt(position);
        for (const { pivot, axle, front, direction } of wheels) {
          pivot.rotation.y = front ? steering : 0;
          axle.rotation.x = distance / wheelRadius * direction;
        }

        const phase = scene.dataset.phase;
        const tunnelLight = 1 - Math.max(0, (position - stops.barrier) / (1 - stops.barrier));
        headlightMaterial.opacity = (phase === 'idle' ? .19 : .36) * tunnelLight;
        const brake = ['error', 'scanning', 'opening', 'waiting'].includes(phase)
          ? 3.2 : phase === 'checking' ? .85 + 2.35 * Math.max(0, (position - .52) / .24) : .85;
        for (const material of brakeMaterials) material.emissiveIntensity = brake;

        canopy.target.position.copy(vehicle.position);
        canopy.position.copy(vehicle.position).add(canopyOffset);
        const depth = Math.max(0, (position - .91) / .09);
        canvas.style.opacity = position === stops.inside ? 0 : 1 - depth ** 2;
        renderer.render(world, camera);
      }

      function resize() {
        const magnification = { gate: 2.15, tracking: 1.35, passage: 1.7 }[scene.dataset.view] || 1;
        renderer.setPixelRatio(Math.min(devicePixelRatio * magnification, 1.25));
        renderer.setSize(Math.max(scene.clientWidth, 1), Math.max(scene.clientHeight, 1), false);
        draw();
      }

      resize();
      scene.classList.add('three-ready');
      renderCar = draw;
      const observer = new ResizeObserver(resize);
      observer.observe(scene);
      const phaseObserver = new MutationObserver(records => {
        if (records.some(record => record.attributeName === 'data-view')) resize();
        else draw();
      });
      phaseObserver.observe(scene, { attributes: true, attributeFilter: ['data-phase', 'data-view'] });
      document.addEventListener('visibilitychange', draw);
      canvas.addEventListener('webglcontextlost', () => {
        scene.classList.remove('three-ready');
        renderCar = () => {};
        observer.disconnect();
        phaseObserver.disconnect();
        document.removeEventListener('visibilitychange', draw);
      });
    } catch (error) {
      renderer?.dispose();
      console.warn('The 3D vehicle could not be rendered.', error);
    }
  }

  window.wusoolDriveway.ready = mountRenderer();
})();
