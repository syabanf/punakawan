// Finds hands in camera pictures, away from the thread the game runs on. See tangan.js.
// MediaPipe reports its use to Google. This worker talks to the game's own site and to nobody else.
const load = self.fetch;
self.fetch = (address, options) => new URL(address.url ?? address, location.href).origin === location.origin
  ? load(address, options)
  : Promise.reject(new TypeError("Only this site"));

let finder;
self.onmessage = ({ data }) => {
  const { landmarks, worldLandmarks } = finder.detectForVideo(data.picture, data.at);
  data.picture.close();
  postMessage(landmarks.map((points, i) => ({ points, shape: worldLandmarks[i] })));
};

try {
  const { HandLandmarker, FilesetResolver } = await import("./vision_bundle.mjs");
  const here = new URL(".", location.href).href;
  finder = await HandLandmarker.createFromOptions(await FilesetResolver.forVisionTasks(here.slice(0, -1), true), {
    baseOptions: { modelAssetPath: `${here}hand_landmarker.task`, delegate: "CPU" },
    runningMode: "VIDEO",
    numHands: 2,
  });
  postMessage("ready");
} catch (problem) {
  postMessage(`broken ${problem}`);
}
