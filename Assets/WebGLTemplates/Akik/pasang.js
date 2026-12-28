// Links a phone to the game. openPair() is the game's end, openPair("1234") the phone's; both act like a WebSocket.
// serve_web.py passes the messages on by itself. On a host that only serves files the two pages talk directly over
// WebRTC instead, and the public PeerJS server introduces them to each other.
function openPair(code) {
  const link = { readyState: 0, onmessage: null, onclose: null, send: null };
  const tell = text => link.onmessage?.({ data: text });
  const end = () => {
    link.readyState = 3;
    link.onclose?.();
  };

  const address = new URL(code ? `pair?code=${code}` : "pair", location.href);
  const server = new WebSocket(address.href.replace(/^http/, "ws"));
  server.onopen = () => {
    link.readyState = 1;
    link.send = text => server.send(text);
  };
  server.onmessage = ({ data }) => tell(data);
  server.onclose = () => {
    if (link.readyState === 1) end();
    else if (code) callGame(code, link, tell, end);
    else awaitPhone(link, tell, end);
  };
  return link;
}

const gameId = code => `punakawan-game-${code}`;
// Kept in the browser, so the game knows a phone that reconnects or loads the page again.
const ME = localStorage.phone ??= Math.random().toString(36).slice(2);
// A phone reports at least once a second. One that goes quiet for this long has locked its screen or left.
const QUIET = 5000;

function awaitPhone(link, tell, end) {
  let phone = null, heard = 0;
  const leave = who => {
    who.close();
    if (phone !== who) return;
    phone = null;
    tell("out");
  };
  const wait = () => {
    const code = String(Math.floor(Math.random() * 10000)).padStart(4, "0"), peer = new Peer(gameId(code));
    peer.on("open", () => {
      if (link.readyState) return;
      link.readyState = 1;
      tell(`code ${code}`);
    });
    // A phone that is already linked does not need the introduction any more, so a break here goes unnoticed.
    peer.on("disconnected", () => setTimeout(() => peer.destroyed || peer.reconnect(), QUIET));
    peer.on("error", problem => {
      if (link.readyState) return;
      peer.destroy();
      if (problem.type === "unavailable-id") wait();
      else end();
    });
    peer.on("connection", caller => {
      caller.on("open", () => {
        if (phone && phone.metadata !== caller.metadata) {
          caller.send("taken");
          setTimeout(() => caller.close(), 1000);
          return;
        }
        const last = phone;
        phone = caller;
        heard = performance.now();
        last?.close();
        caller.send("in");
        tell("in");
      });
      caller.on("data", data => {
        if (phone !== caller) return;
        heard = performance.now();
        tell(`pad ${data}`);
      });
      caller.on("close", () => leave(caller));
    });
    // Tells the other side at once.
    addEventListener("pagehide", () => peer.destroy());
  };

  link.send = text => phone?.send(text);
  setInterval(() => phone && performance.now() - heard > QUIET && leave(phone), 1000);
  wait();
}

function callGame(code, link, tell, end) {
  const peer = new Peer();
  const stop = why => {
    if (link.readyState === 3) return;
    clearTimeout(late);
    if (why) tell(why);
    end();
    peer.destroy();
  };
  const late = setTimeout(stop, 15000, "blocked");
  addEventListener("pagehide", () => peer.destroy());
  peer.on("error", problem => {
    if (!link.readyState) stop(problem.type === "peer-unavailable" ? "wrong" : null);
  });
  peer.on("open", () => {
    const game = peer.connect(gameId(code), { serialization: "json", metadata: ME });
    game.on("open", () => {
      clearTimeout(late);
      link.readyState = 1;
      link.send = text => game.send(text);
    });
    game.on("data", tell);
    game.on("close", () => stop());
  });
}
