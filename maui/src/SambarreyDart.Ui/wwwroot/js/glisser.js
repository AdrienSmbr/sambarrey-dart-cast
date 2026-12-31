// Glisser une ligne au doigt : [data-drag] se déplace, [data-drop] la reçoit. La poignée [data-grip] part tout de suite,
// le reste de la ligne après un appui long, pour laisser la liste défiler. Safari 12 : événements tactiles seulement.
window.dartGlisser = function (root, page) {
  var LONG_PRESS = 350, SLOP = 8, EDGE = 48;
  var drag = null;

  function scroller() { return root.closest('.modal-body'); }

  function targetAt(x, y) {
    var found = document.elementFromPoint(x, y);
    var target = found && found.closest('[data-drop]');
    return target && root.contains(target) ? target : null;
  }

  function lift() {
    drag.active = true;
    drag.row.classList.add('drag-row');
  }

  function aim(target) {
    if (drag.target === target) return;
    if (drag.target) drag.target.classList.remove('drag-over');
    if (target) target.classList.add('drag-over');
    drag.target = target;
  }

  function stop() {
    if (!drag) return;
    clearTimeout(drag.timer);
    aim(null);
    drag.row.classList.remove('drag-row');
    drag.row.style.transform = '';
    drag = null;
  }

  root.addEventListener('touchstart', function (e) {
    stop();
    var row = e.touches.length === 1 && e.target.closest('[data-drag]');
    if (!row || e.target.closest('[data-no-drag]')) return;
    var touch = e.touches[0];
    drag = { row: row, grip: !!e.target.closest('[data-grip]'), x: touch.clientX, y: touch.clientY, scroll: scroller().scrollTop, active: false, target: null };
    if (!drag.grip) drag.timer = setTimeout(lift, LONG_PRESS);
  }, { passive: true });

  root.addEventListener('touchmove', function (e) {
    if (!drag) return;
    var touch = e.touches[0], dx = touch.clientX - drag.x, dy = touch.clientY - drag.y;
    if (!drag.active) {
      if (drag.grip) e.preventDefault();
      if (Math.abs(dx) + Math.abs(dy) < SLOP) return;
      if (!drag.grip) { stop(); return; }
      lift();
    }
    e.preventDefault();
    var body = scroller(), box = body.getBoundingClientRect();
    if (touch.clientY < box.top + EDGE) body.scrollTop -= 8;
    else if (touch.clientY > box.bottom - EDGE) body.scrollTop += 8;
    drag.row.style.transform = 'translate(' + dx + 'px,' + (dy + body.scrollTop - drag.scroll) + 'px)';
    aim(targetAt(touch.clientX, touch.clientY));
  }, { passive: false });

  root.addEventListener('touchend', function (e) {
    if (!drag) return;
    var active = drag.active, from = drag.row.getAttribute('data-drag'), to = drag.target && drag.target.getAttribute('data-drop');
    stop();
    if (!active) return;
    e.preventDefault(); // pas de clic à la fin d'un glissement
    if (to !== null && to !== from) page.invokeMethodAsync('Drop', from, to);
  }, { passive: false });

  root.addEventListener('touchcancel', stop);
  root.addEventListener('contextmenu', function (e) { e.preventDefault(); });
};
