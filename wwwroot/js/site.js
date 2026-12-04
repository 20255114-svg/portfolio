(function () {
    'use strict';
    var root = document.documentElement;
    var reduceMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    function qsa(sel, ctx) { return Array.prototype.slice.call((ctx || document).querySelectorAll(sel)); }

    function toast(message) {
        var t = document.createElement('div');
        t.className = 'toast';
        t.textContent = message;
        document.body.appendChild(t);
        setTimeout(function () { t.remove(); }, 2500);
    }

    /* ---------- theme toggle (remembered; defaults to system theme) ---------- */
    function initTheme() {
        qsa('[data-theme-toggle]').forEach(function (btn) {
            btn.addEventListener('click', function () {
                var next = root.getAttribute('data-theme') === 'dark' ? 'light' : 'dark';
                root.setAttribute('data-theme', next);
                try { localStorage.setItem('theme', next); } catch (e) { }
            });
        });
        var mq = window.matchMedia('(prefers-color-scheme: dark)');
        var onChange = function (e) {
            var stored = null;
            try { stored = localStorage.getItem('theme'); } catch (err) { }
            if (!stored) { root.setAttribute('data-theme', e.matches ? 'dark' : 'light'); }
        };
        if (mq.addEventListener) { mq.addEventListener('change', onChange); }
    }

    /* ---------- mobile menu ---------- */
    function initNav() {
        var btn = document.querySelector('[data-nav-toggle]');
        var nav = document.querySelector('[data-nav]');
        if (!btn || !nav) return;
        btn.addEventListener('click', function () {
            var open = nav.classList.toggle('open');
            btn.setAttribute('aria-expanded', open ? 'true' : 'false');
        });
    }

    /* ---------- skeleton loaders for images ---------- */
    function initSkeletons() {
        qsa('.media').forEach(function (box) {
            var img = box.querySelector('img');
            if (!img || img.complete) return;
            box.classList.add('is-loading');
            var done = function () { box.classList.remove('is-loading'); };
            img.addEventListener('load', done);
            img.addEventListener('error', done);
        });
    }

    /* ---------- smooth page transitions ---------- */
    function initTransitions() {
        if (reduceMotion) return;
        document.addEventListener('click', function (e) {
            if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
            var a = e.target.closest ? e.target.closest('a[href]') : null;
            if (!a) return;
            if ((a.target && a.target !== '_self') || a.hasAttribute('download')) return;
            var url;
            try { url = new URL(a.href, location.href); } catch (err) { return; }
            if (url.origin !== location.origin) return;
            if (url.pathname === location.pathname && url.search === location.search) return;
            e.preventDefault();
            document.body.classList.add('leaving');
            setTimeout(function () { location.href = url.href; }, 170);
        });
        window.addEventListener('pageshow', function () { document.body.classList.remove('leaving'); });
    }

    /* ---------- lightbox with arrows, keyboard and swipe ---------- */
    function initLightbox() {
        var links = qsa('[data-lightbox]');
        if (!links.length) return;
        var overlay = null, stage, caption, group = [], index = 0, startX = null;

        function build() {
            overlay = document.createElement('div');
            overlay.className = 'lightbox';
            overlay.setAttribute('role', 'dialog');
            overlay.setAttribute('aria-modal', 'true');
            overlay.innerHTML = '<button class="lb-close" type="button" aria-label="Close">&times;</button>' +
                '<button class="lb-prev" type="button" aria-label="Previous image">&#8249;</button>' +
                '<div class="lb-stage"></div>' +
                '<button class="lb-next" type="button" aria-label="Next image">&#8250;</button>' +
                '<div class="lb-caption"></div>';
            document.body.appendChild(overlay);
            stage = overlay.querySelector('.lb-stage');
            caption = overlay.querySelector('.lb-caption');
            overlay.querySelector('.lb-close').addEventListener('click', close);
            overlay.querySelector('.lb-prev').addEventListener('click', function (e) { e.stopPropagation(); show(index - 1); });
            overlay.querySelector('.lb-next').addEventListener('click', function (e) { e.stopPropagation(); show(index + 1); });
            overlay.addEventListener('click', function (e) { if (e.target === overlay || e.target === stage) close(); });
            overlay.addEventListener('touchstart', function (e) { startX = e.changedTouches[0].clientX; }, { passive: true });
            overlay.addEventListener('touchend', function (e) {
                if (startX === null) return;
                var dx = e.changedTouches[0].clientX - startX;
                startX = null;
                if (Math.abs(dx) > 50) { show(dx < 0 ? index + 1 : index - 1); }
            }, { passive: true });
        }

        function show(i) {
            if (!group.length) return;
            index = (i + group.length) % group.length;
            var a = group[index];
            stage.innerHTML = '';
            var img = new Image();
            img.alt = a.getAttribute('data-caption') || '';
            img.src = a.href;
            stage.appendChild(img);
            caption.textContent = (a.getAttribute('data-caption') || '') + (group.length > 1 ? '   (' + (index + 1) + ' / ' + group.length + ')' : '');
            overlay.classList.add('open');
        }

        function close() { if (overlay) { overlay.classList.remove('open'); stage.innerHTML = ''; } }

        links.forEach(function (a) {
            a.addEventListener('click', function (e) {
                e.preventDefault();
                if (!overlay) build();
                var name = a.getAttribute('data-lightbox');
                group = links.filter(function (l) { return l.getAttribute('data-lightbox') === name; });
                show(group.indexOf(a));
            });
        });

        document.addEventListener('keydown', function (e) {
            if (!overlay || !overlay.classList.contains('open')) return;
            if (e.key === 'Escape') close();
            else if (e.key === 'ArrowLeft') show(index - 1);
            else if (e.key === 'ArrowRight') show(index + 1);
        });
    }

    /* ---------- drag-and-drop upload zone with previews + progress ---------- */
    function fmtSize(n) {
        if (n < 1024) return n + ' B';
        if (n < 1048576) return (n / 1024).toFixed(0) + ' KB';
        return (n / 1048576).toFixed(1) + ' MB';
    }

    function initDropzones() {
        qsa('[data-dropzone]').forEach(function (zone) {
            var input = zone.querySelector('input[type=file]');
            var previews = zone.querySelector('[data-dz-previews]');
            var browse = zone.querySelector('[data-dz-browse]');
            var dt = new DataTransfer();

            function sync() { input.files = dt.files; render(); }

            function add(files) {
                files.forEach(function (f) {
                    var exists = Array.prototype.some.call(dt.files, function (x) { return x.name === f.name && x.size === f.size; });
                    if (!exists) dt.items.add(f);
                });
                sync();
            }

            function removeAt(i) {
                var next = new DataTransfer();
                Array.prototype.forEach.call(dt.files, function (f, j) { if (j !== i) next.items.add(f); });
                dt = next;
                sync();
            }

            function render() {
                previews.innerHTML = '';
                Array.prototype.forEach.call(dt.files, function (f, i) {
                    var item = document.createElement('div');
                    item.className = 'dz-item';
                    var thumb = document.createElement('div');
                    thumb.className = 'dz-thumb';
                    if (f.type && f.type.indexOf('image/') === 0) {
                        var img = document.createElement('img');
                        img.alt = '';
                        img.src = URL.createObjectURL(f);
                        thumb.appendChild(img);
                    } else {
                        var ext = (f.name.split('.').pop() || 'file').toUpperCase().slice(0, 4);
                        thumb.innerHTML = '<span class="ft">' + ext + '</span>';
                    }
                    var name = document.createElement('div');
                    name.className = 'dz-name';
                    name.title = f.name;
                    name.textContent = f.name;
                    var size = document.createElement('div');
                    size.className = 'muted';
                    size.textContent = fmtSize(f.size) + (f.size > 52428800 ? ' - too large (max 50 MB)' : '');
                    var rm = document.createElement('button');
                    rm.type = 'button';
                    rm.className = 'dz-remove';
                    rm.setAttribute('aria-label', 'Remove ' + f.name);
                    rm.innerHTML = '&times;';
                    rm.addEventListener('click', function () { removeAt(i); });
                    item.appendChild(thumb); item.appendChild(name); item.appendChild(size); item.appendChild(rm);
                    previews.appendChild(item);
                });
            }

            if (browse) browse.addEventListener('click', function () { input.click(); });
            input.addEventListener('change', function () { add(Array.prototype.slice.call(input.files)); });

            ['dragenter', 'dragover'].forEach(function (ev) {
                zone.addEventListener(ev, function (e) { e.preventDefault(); zone.classList.add('drag-over'); });
            });
            ['dragleave', 'drop'].forEach(function (ev) {
                zone.addEventListener(ev, function (e) { e.preventDefault(); zone.classList.remove('drag-over'); });
            });
            zone.addEventListener('drop', function (e) {
                if (e.dataTransfer && e.dataTransfer.files) add(Array.prototype.slice.call(e.dataTransfer.files));
            });
        });
    }

    /* forms with files are sent with XHR so we can show a real progress bar */
    function initUploadForms() {
        qsa('form[data-upload]').forEach(function (form) {
            form.addEventListener('submit', function (e) {
                var hasFiles = qsa('input[type=file]', form).some(function (i) { return i.files && i.files.length; });
                if (!hasFiles || !window.XMLHttpRequest || !window.FormData) return;
                e.preventDefault();

                var bar = form.querySelector('.progress');
                var fill = form.querySelector('.progress-bar');
                var label = form.querySelector('.progress-text');
                var submit = form.querySelector('button[type=submit]');
                if (submit) submit.disabled = true;
                if (bar) bar.hidden = false;

                var xhr = new XMLHttpRequest();
                xhr.open('POST', form.action);
                xhr.upload.addEventListener('progress', function (ev) {
                    if (!ev.lengthComputable) return;
                    var pct = Math.round(ev.loaded / ev.total * 100);
                    if (fill) fill.style.width = pct + '%';
                    if (label) label.textContent = pct >= 100 ? 'Saving...' : pct + '%';
                });
                xhr.addEventListener('load', function () {
                    if (xhr.responseURL && xhr.responseURL !== location.href) {
                        try { history.replaceState(null, '', xhr.responseURL); } catch (err) { }
                    }
                    document.open();
                    document.write(xhr.responseText);
                    document.close();
                });
                xhr.addEventListener('error', function () {
                    if (submit) submit.disabled = false;
                    if (bar) bar.hidden = true;
                    toast('Upload failed. Check your connection and try again.');
                });
                xhr.send(new FormData(form));
            });
        });
    }

    /* ---------- drag-to-reorder project folders (editor only) ---------- */
    function initReorder() {
        var grid = document.querySelector('[data-reorder="true"]');
        if (!grid) return;
        var tokenInput = document.querySelector('#csrf input[name="__RequestVerificationToken"]');
        var dragged = null;

        function save() {
            var ids = qsa('.folder[data-id]', grid).map(function (f) { return parseInt(f.getAttribute('data-id'), 10); });
            var token = tokenInput ? tokenInput.value : '';
            fetch(grid.getAttribute('data-reorder-url'), {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token },
                body: JSON.stringify({ courseId: parseInt(grid.getAttribute('data-course'), 10), ids: ids })
            }).then(function (r) { toast(r.ok ? 'Order saved' : 'Could not save the order'); })
              .catch(function () { toast('Could not save the order'); });
        }

        qsa('.folder[data-id]', grid).forEach(function (f) {
            f.setAttribute('draggable', 'true');
            f.addEventListener('dragstart', function (e) {
                dragged = f;
                f.classList.add('dragging');
                e.dataTransfer.effectAllowed = 'move';
                e.dataTransfer.setData('text/plain', f.getAttribute('data-id'));
            });
            f.addEventListener('dragend', function () {
                f.classList.remove('dragging');
                if (dragged) { dragged = null; save(); }
            });
            f.addEventListener('dragover', function (e) {
                e.preventDefault();
                if (!dragged || dragged === f) return;
                if (dragged.getAttribute('data-featured') !== f.getAttribute('data-featured')) return;
                var rect = f.getBoundingClientRect();
                var after = (e.clientX - rect.left) / rect.width > 0.5;
                grid.insertBefore(dragged, after ? f.nextSibling : f);
            });
        });
    }

    /* ---------- dark mode only: a text bubble appears when you click empty space ---------- */
    function initBubbles() {
        var messages = ['Hello there!', 'Nice night for coding', 'Thanks for visiting', 'Try opening a folder', 'Stay curious', 'Dark mode on'];
        var blocked = 'a, button, input, select, textarea, label, summary, option, .folder, .card, .btn, .chip, .site-header, .site-footer, .lightbox, .dropzone, .files, .table-wrap, form, img, video, iframe, figure';
        document.addEventListener('click', function (e) {
            if (root.getAttribute('data-theme') !== 'dark') return;
            if (e.target.closest && e.target.closest(blocked)) return;
            var sel = window.getSelection ? String(window.getSelection()) : '';
            if (sel) return;
            var b = document.createElement('div');
            b.className = 'bubble';
            b.textContent = messages[Math.floor(Math.random() * messages.length)];
            b.style.left = e.clientX + 'px';
            b.style.top = e.clientY + 'px';
            document.body.appendChild(b);
            b.addEventListener('animationend', function () { b.remove(); });
        });
    }

    initTheme();
    initNav();
    initSkeletons();
    initTransitions();
    initLightbox();
    initDropzones();
    initUploadForms();
    initReorder();
    initBubbles();
})();