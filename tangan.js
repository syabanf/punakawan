// Hands in front of the camera as the controller of Mode Arcade. HandReader turns hand landmarks into a stick, an aim and
// buttons; openHands runs the camera, the detector (tangan/pekerja.js) and the small picture of the player.

const HAND = { DRINK: 1, SPARKS: 4, DASH: 5, CLIMB: 6, BEAM: 7, SHIELD: 10, SLAM: 11, SINK: 14, RUSH: 15 };
const span = (a, b) => Math.hypot(a.x - b.x, a.y - b.y, (a.z ?? 0) - (b.z ?? 0));

/** What the fingers do, from landmarks in metres, so that it does not matter how the hand is turned. */
function handShape(p) {
  const out = [[8, 6], [12, 10], [16, 14], [20, 18]].map(([tip, joint]) => span(p[0], p[tip]) > span(p[0], p[joint]) * 1.12);
  const [index, middle, ring, little] = out;
  if (middle && ring && span(p[4], p[8]) < span(p[0], p[9]) * 0.55) return "pinch";
  if (index && middle && ring) return little ? "open" : "three";
  if (index && middle && !little) return "two";
  return out.some(Boolean) ? null : "fist";
}

class HandReader {
  // Everything is measured in palms (wrist to middle knuckle), so the distance to the camera does not matter.
  static REST = 0.35;
  static FULL = 1.1;
  static LIFT = 0.6;
  static STEADY = 1500;
  static GONE = 250;

  constructor() {
    this.calibrate();
  }

  calibrate() {
    this.palm = 0;
    this.progress = 0;
    this.close = false;
    this.sides = [null, null];
  }

  /** hands: landmarks in the picture and in metres. aspect: width of the picture over its height. now: milliseconds. */
  read(hands, aspect, now) {
    // As in a mirror: x to the right, y up, both in heights of the picture.
    this.place(hands.map(({ points, shape }) => {
      const flat = i => ({ x: (1 - points[i].x) * aspect, y: 1 - points[i].y });
      const corners = [0, 5, 17].map(flat);
      return {
        x: (corners[0].x + corners[1].x + corners[2].x) / 3,
        y: (corners[0].y + corners[1].y + corners[2].y) / 3,
        palm: span(flat(0), flat(9)),
        shape: handShape(shape),
      };
    }), now);
    if (!this.palm) this.settle(now);
    return this.palm ? this.buttons() : null;
  }

  /** The left hand is the one on the left. A single hand is the one it was closest to. */
  place(seen, now) {
    seen.sort((a, b) => a.x - b.x);
    let found = seen;
    if (seen.length === 1) {
      const [one] = seen, gap = side => side ? Math.hypot(one.x - side.x, one.y - side.y) : Infinity;
      found = gap(this.sides[1]) < gap(this.sides[0]) ? [null, one] : [one, null];
    }
    this.sides = this.sides.map((side, i) => {
      const hand = found[i];
      if (!hand) return side && now - side.at < HandReader.GONE ? side : side && { x: side.x, y: side.y, home: side.home, at: side.at, lost: true };
      if (!side || side.lost) return { ...hand, home: side?.home, held: null, last: hand.shape, at: now };
      // A shape counts from the second picture on, so one bad picture presses nothing.
      return {
        home: side.home, at: now, last: hand.shape, palm: hand.palm,
        x: side.x + (hand.x - side.x) * 0.6, y: side.y + (hand.y - side.y) * 0.6,
        held: hand.shape && hand.shape === side.last ? hand.shape : side.held,
      };
    });
  }

  /** Both palms open, apart and still: where they are becomes the middle of the two sticks. */
  settle(now) {
    const [left, right] = this.sides, ready = [left, right].every(side => side && !side.lost && side.held === "open");
    const palm = ready && (left.palm + right.palm) / 2;
    if (!ready || right.x - left.x < palm * 3 || this.sides.some(side => side.home && span(side, side.home) > palm * 0.3)) {
      for (const side of this.sides) if (side) side.home = null;
      this.progress = 0;
      return;
    }
    if (!left.home || !right.home) {
      for (const side of this.sides) side.home = { x: side.x, y: side.y };
      this.since = now;
    }
    this.progress = Math.min((now - this.since) / HandReader.STEADY, 1);
    if (this.progress < 1) return;
    for (const side of this.sides) side.home = { x: side.x, y: side.y };
    this.palm = palm;
  }

  offset(side) {
    return side && !side.lost ? { x: (side.x - side.home.x) / this.palm, y: (side.y - side.home.y) / this.palm } : { x: 0, y: 0 };
  }

  static stick({ x, y }) {
    const far = Math.hypot(x, y), pull = Math.min((far - HandReader.REST) / (HandReader.FULL - HandReader.REST), 1);
    return pull > 0 ? [x / far * pull, y / far * pull] : [0, 0];
  }

  buttons() {
    const [left, right] = this.sides, there = side => !!side && !side.lost, both = there(left) && there(right);
    const l = there(left) ? left.held : null, r = there(right) ? right.held : null;
    // Hands that touch hide each other from the detector, so near is enough.
    this.close = both && right.x - left.x < this.palm * (this.close ? 2.6 : 2.2);
    if (this.close) {
      const pressed = l === "open" && r === "open" ? HAND.SHIELD : l === "fist" && r === "fist" ? HAND.SLAM : null;
      return { move: [0, 0], aim: [0, 0], mask: pressed ? 1 << pressed : 0, both };
    }
    const from = this.offset(left), to = this.offset(right);
    let mask = 0;
    const press = bit => mask |= 1 << bit;
    // Both hands up or down together lift or sink him, and steer nothing else.
    const rise = both && Math.min(Math.abs(from.y), Math.abs(to.y)) > HandReader.LIFT && from.y * to.y > 0 ? Math.sign(from.y) : 0;
    if (rise) {
      press(rise > 0 ? HAND.CLIMB : HAND.SINK);
      from.y = to.y = 0;
    }
    if (l === "fist") press(HAND.RUSH);
    if (r === "fist") press(HAND.BEAM);
    if (r === "pinch") press(HAND.SPARKS);
    if (r === "two") press(HAND.DASH);
    if (r === "three") press(HAND.DRINK);
    return { move: HandReader.stick(from), aim: HandReader.stick(to), mask, both };
  }
}

/** tell receives "steady" (hold both palms up), "ready", "hands <stick> <mask> <aim>" or "failed <why>". */
function openHands(tell) {
  const reader = new HandReader(), video = document.createElement("video"), picture = document.getElementById("hands"), pen = picture.getContext("2d");
  const BONES = [[0, 1, 2, 3, 4], [0, 5, 6, 7, 8], [5, 9, 10, 11, 12], [9, 13, 14, 15, 16], [13, 17, 18, 19, 20], [0, 17]];
  let worker, camera, closed = false, english = false;
  video.muted = video.playsInline = true;

  const close = () => {
    closed = true;
    worker?.terminate();
    camera?.getTracks().forEach(track => track.stop());
    picture.style.display = "none";
  };
  const fail = why => {
    if (closed) return;
    close();
    tell(`failed ${why}`);
  };

  const look = async () => {
    if (closed) return;
    // One picture at a time: the next one waits until the detector is done with this one.
    try {
      const shot = await createImageBitmap(video);
      if (!closed) worker.postMessage({ picture: shot, at: performance.now() }, [shot]);
    } catch { next(); }
  };
  const next = () => video.requestVideoFrameCallback ? video.requestVideoFrameCallback(look) : requestAnimationFrame(look);

  const seen = hands => {
    const steady = !reader.palm, state = reader.read(hands, video.videoWidth / video.videoHeight, performance.now());
    draw(hands, state);
    if (state && steady) tell("ready");
    if (state) tell(`hands ${[...state.move, state.mask, ...state.aim].map(n => +n.toFixed(3)).join(" ")}`);
    next();
  };

  const draw = (hands, state) => {
    if (picture.style.display === "none") return;
    const w = picture.width = Math.round(picture.clientWidth * devicePixelRatio), h = picture.height = Math.round(w * 0.75);
    const wide = h * video.videoWidth / video.videoHeight, shift = (w - wide) / 2;
    const spot = p => [shift + (1 - p.x) * wide, p.y * h];
    pen.save();
    pen.translate(w - shift, 0);
    pen.scale(-1, 1);
    pen.drawImage(video, 0, 0, wide, h);
    pen.restore();
    pen.fillStyle = "#14131c66";
    pen.fillRect(0, 0, w, h);
    pen.lineCap = pen.lineJoin = "round";
    pen.lineWidth = w / 90;
    pen.strokeStyle = "#5fd6a0";
    for (const { points } of hands)
      for (const bone of BONES) {
        pen.beginPath();
        for (const i of bone) pen.lineTo(...spot(points[i]));
        pen.stroke();
      }
    pen.lineWidth = w / 160;
    pen.strokeStyle = "#e0a43c";
    if (state)
      for (const { home } of reader.sides) {
        pen.beginPath();
        pen.arc(shift + home.x * h, (1 - home.y) * h, HandReader.REST * reader.palm * h, 0, 7);
        pen.stroke();
      }
    else {
      pen.fillStyle = "#e0a43c";
      pen.fillRect(0, h * 0.97, w * reader.progress, h * 0.03);
    }
    if (state?.both ?? hands.length === 2) return;
    pen.fillStyle = "#14131cd0";
    pen.fillRect(0, 0, w, h * 0.14);
    pen.fillStyle = "#f2e6cf";
    pen.font = `600 ${h * 0.07}px Inter, system-ui, sans-serif`;
    pen.textAlign = "center";
    pen.fillText(english ? "Show both hands" : "Perlihatkan kedua tangan", w / 2, h * 0.095);
  };

  (async () => {
    try {
      camera = await navigator.mediaDevices.getUserMedia({ video: { width: 640, height: 480, frameRate: 30, facingMode: "user" } });
    } catch (problem) {
      return fail(problem.name === "NotAllowedError" ? "denied" : "camera");
    }
    if (closed) return camera.getTracks().forEach(track => track.stop());
    camera.getVideoTracks()[0].onended = () => fail("camera");
    video.srcObject = camera;
    await video.play();
    worker = new Worker("tangan/pekerja.js", { type: "module" });
    worker.onerror = () => fail("detector");
    worker.onmessage = ({ data }) => {
      if (Array.isArray(data)) return seen(data);
      if (data !== "ready") return fail("detector");
      tell("steady");
      next();
    };
  })().catch(() => fail("detector"));

  return {
    close,
    calibrate() {
      reader.calibrate();
      tell("steady");
    },
    /** Where the picture of the player goes, in shares of the window. No width hides it. */
    show(x, y, width, inEnglish) {
      english = inEnglish;
      picture.style.cssText = width ? `display: block; left: ${x * 100}vw; top: ${y * 100}vh; width: ${width * 100}vw` : "display: none";
    },
  };
}
