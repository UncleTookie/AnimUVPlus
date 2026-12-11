// Table-of-contents highlight.
(function () {
  var links = Array.prototype.slice.call(document.querySelectorAll('.toc a'));
  var map = {};
  links.forEach(function (a) { map[a.getAttribute('href').slice(1)] = a; });

  var targets = Array.prototype.slice.call(document.querySelectorAll('main h2[id], main h3[id]'));

  if ('IntersectionObserver' in window) {
    var visible = new Set();
    var io = new IntersectionObserver(function (entries) {
      entries.forEach(function (e) {
        if (e.isIntersecting) visible.add(e.target.id); else visible.delete(e.target.id);
      });
      var current = targets.find(function (t) { return visible.has(t.id); });
      if (!current) return;
      links.forEach(function (a) { a.classList.remove('is-active'); });
      if (map[current.id]) map[current.id].classList.add('is-active');
    }, { rootMargin: '0px 0px -70% 0px' });
    targets.forEach(function (t) { io.observe(t); });
  }

})();
