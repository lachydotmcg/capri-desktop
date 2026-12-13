(function () {
  "use strict";
  if (window.top === window.self) return;
  document.documentElement.inert = true;
  document.documentElement.style.setProperty("display", "none", "important");
})();
