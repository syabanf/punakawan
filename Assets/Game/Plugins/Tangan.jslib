// The page's side of the hand control. See tangan.js in the web template and Tangan.cs.
mergeInto(LibraryManager.library, {
  $tangan: { link: null },

  HandsOpen__deps: ["$tangan"],
  HandsOpen: function () {
    if (tangan.link) tangan.link.close();
    tangan.link = openHands(function (text) { SendMessage("Tangan", "Receive", text); });
  },

  HandsClose__deps: ["$tangan"],
  HandsClose: function () {
    if (tangan.link) tangan.link.close();
    tangan.link = null;
  },

  HandsCalibrate__deps: ["$tangan"],
  HandsCalibrate: function () {
    if (tangan.link) tangan.link.calibrate();
  },

  HandsShow__deps: ["$tangan"],
  HandsShow: function (x, y, width, english) {
    if (tangan.link) tangan.link.show(x, y, width, !!english);
  },
});
