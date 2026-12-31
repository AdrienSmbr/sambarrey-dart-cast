// Clavier à l'écran : l'app donne sa hauteur (MainPage), la page s'arrête au-dessus et le champ saisi reste visible.
(function () {
  var current = 0;

  function reveal() {
    var field = document.activeElement;
    if (!current || !field || field.tagName !== 'INPUT') return;
    for (var box = field.parentElement; box; box = box.parentElement) {
      if (box.scrollHeight <= box.clientHeight || getComputedStyle(box).overflowY !== 'auto') continue;
      var inside = field.getBoundingClientRect(), outside = box.getBoundingClientRect();
      box.scrollTop += inside.top - outside.top - (outside.height - inside.height) / 2;
      return;
    }
  }

  window.dartKeyboard = function (height) {
    if (height === current) return;
    current = height;
    var root = document.documentElement;
    root.style.setProperty('--keyboard', height + 'px');
    if (height) root.setAttribute('data-keyboard', ''); else root.removeAttribute('data-keyboard');
    reveal();
  };

  document.addEventListener('focusin', reveal);
})();
