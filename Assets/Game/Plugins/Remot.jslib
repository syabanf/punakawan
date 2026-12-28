// The page's side of the phone controller: a socket to the server that hands out codes. See serve_web.py and Remot.cs.
mergeInto(LibraryManager.library, {
  $remot: { socket: null },

  RemotOpen__deps: ["$remot"],
  RemotOpen: function () {
    if (remot.socket) return;
    var socket = remot.socket = new WebSocket(location.origin.replace(/^http/, "ws") + "/pair");
    socket.onmessage = function (event) {
      var words = event.data.split(" ");
      if (words[0] !== "code") return SendMessage("Remot", "Receive", event.data);
      // A phone cannot reach "localhost", so it needs the address of this computer on the network.
      var here = /^(localhost|127\.0\.0\.1)$/.test(location.hostname);
      SendMessage("Remot", "Receive", "code " + words[1] + " " + (here ? "http://" + words[2] + ":" + location.port : location.origin));
    };
    socket.onclose = function () {
      remot.socket = null;
      SendMessage("Remot", "Receive", "lost");
    };
  },

  RemotSend__deps: ["$remot"],
  RemotSend: function (text) {
    if (remot.socket && remot.socket.readyState === 1) remot.socket.send(UTF8ToString(text));
  },
});
