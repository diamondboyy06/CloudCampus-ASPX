/* ==========================================================================
   CloudCampus UI Engine v5 Ultra (Thuần JS, 0 phụ thuộc ngoài)
   - Cloud Console Sidebar tự động + Breadcrumb
   - Command Palette (Ctrl+K / Cmd+K) tìm tiếng Việt không dấu
   - Subtle Spotlight Hover, Mobile Drawer, Password Toggle, Copy 1 chạm
   - V5: Auto Floating Toast sau Postback, Instant Table Filter cho mọi bảng dài,
     Page Top Progress Bar, Scroll-to-Top, Preset Firewall/Coupon helpers
   ========================================================================== */
(function () {
  "use strict";

  function foldVi(str) {
    return (str || "")
      .toLowerCase()
      .normalize("NFD")
      .replace(/[\u0300-\u036f]/g, "")
      .replace(/đ/g, "d");
  }

  var ICONS = {
    sun: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41"/></svg>',
    moon: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z"/></svg>',
    eye: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12s3-7 10-7 10 7 10 7-3 7-10 7-10-7-10-7Z"/><circle cx="12" cy="12" r="3"/></svg>',
    eyeOff: '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M9.88 9.88a3 3 0 1 0 4.24 4.24"/><path d="M10.73 5.08A10.43 10.43 0 0 1 12 5c7 0 10 7 10 7a13.16 13.16 0 0 1-1.67 2.68"/><path d="M6.61 6.61A13.526 13.526 0 0 0 2 12s3 7 10 7a9.74 9.74 0 0 0 5.39-1.61"/><line x1="2" y1="2" x2="22" y2="22"/></svg>',
    check: '<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><polyline points="20 6 9 17 4 12"/></svg>',
    alert: '<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"><circle cx="12" cy="12" r="10"/><line x1="12" y1="8" x2="12" y2="12"/><line x1="12" y1="16" x2="12.01" y2="16"/></svg>',
    search: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2"><circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/></svg>',
    up: '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.3" stroke-linecap="round" stroke-linejoin="round"><polyline points="18 15 12 9 6 15"/></svg>'
  };

  function updateThemeButton() {
    var cur = document.documentElement.getAttribute("data-theme") === "dark" ? "dark" : "light";
    var btn = document.getElementById("btnTheme");
    if (btn) {
      var isDark = cur === "dark";
      btn.innerHTML = (isDark ? ICONS.sun : ICONS.moon) + "<span>" + (isDark ? "Sáng" : "Tối") + "</span>";
      btn.setAttribute("aria-pressed", isDark ? "true" : "false");
    }
    document.querySelectorAll("[data-theme-choice]").forEach(function (el) {
      var active = el.getAttribute("data-theme-choice") === cur;
      el.classList.toggle("secondary", !active);
      el.setAttribute("aria-pressed", active ? "true" : "false");
    });
  }

  window.ccSetTheme = function (theme) {
    var next = theme === "dark" ? "dark" : "light";
    document.documentElement.setAttribute("data-theme", next);
    try { localStorage.setItem("cloudcampus-theme", next); } catch (e) { }
    updateThemeButton();
  };

  window.ccToggleTheme = function () {
    var cur = document.documentElement.getAttribute("data-theme") === "dark" ? "dark" : "light";
    window.ccSetTheme(cur === "dark" ? "light" : "dark");
  };

  // Điền nhanh tài khoản Demo (Account/Login.aspx)
  window.ccFillDemo = function (email, pass) {
    var eInput = document.querySelector('input[id$="txtEmail"]');
    var pInput = document.querySelector('input[id$="txtPassword"]');
    if (eInput) { eInput.value = email; eInput.focus(); }
    if (pInput) { pInput.value = pass; }
    window.ccToast("Đã điền sẵn tài khoản demo " + email + " — bấm Đăng nhập ngay!", "ok");
  };

  // Điền nhanh preset Tường lửa (Customer/Firewall.aspx)
  window.ccFillFirewall = function (port, proto, action, sourceIp) {
    var p = document.querySelector('input[id$="txtPort"]');
    var pr = document.querySelector('select[id$="ddlProtocol"]');
    var ac = document.querySelector('select[id$="ddlAction"]');
    var ip = document.querySelector('input[id$="txtSourceIp"]');
    if (p) p.value = String(port);
    if (pr) pr.value = proto;
    if (ac) ac.value = action;
    if (ip) { ip.value = sourceIp; ip.focus(); }
    window.ccToast("Đã điền mẫu quy tắc cổng " + port + " (" + proto + " · " + sourceIp + ")", "ok");
  };

  // Điền nhanh mã giảm giá vào tất cả thẻ gói (Customer/Plans.aspx)
  window.ccApplyCouponAll = function (code) {
    var inputs = document.querySelectorAll('input[id*="txtCoupon"]');
    inputs.forEach(function (inp) { inp.value = code; });
    window.ccToast("Đã điền mã " + code + " vào tất cả gói dịch vụ!", "ok");
  };

  // Sao chép văn bản bất kỳ + hiện Toast phản hồi
  window.ccCopyText = function (text, label) {
    var val = (text || "").trim();
    if (!val) return;
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(val).then(function () {
        window.ccToast("Đã sao chép " + (label || "nội dung") + " vào clipboard.", "ok");
      }).catch(function () {
        window.ccToast("Không thể sao chép tự động — trình duyệt từ chối quyền clipboard.", "err");
      });
    } else {
      window.ccToast("Trình duyệt không hỗ trợ sao chép clipboard tự động.", "err");
    }
  };

  // Hệ thống Toast nổi góc phải dưới
  window.ccToast = function (message, kind) {
    if (!message) return;
    var stack = document.getElementById("ccToastStack");
    if (!stack) {
      stack = document.createElement("div");
      stack.id = "ccToastStack";
      stack.className = "cc-toast-stack";
      stack.setAttribute("aria-live", "polite");
      document.body.appendChild(stack);
    }
    var item = document.createElement("div");
    item.className = "cc-toast " + (kind === "err" ? "err" : "ok");
    item.innerHTML =
      '<span class="cc-toast-ico">' + (kind === "err" ? ICONS.alert : ICONS.check) + '</span>' +
      '<span></span>' +
      '<button type="button" class="cc-toast-close" aria-label="Đóng">×</button>';
    item.querySelector("span:nth-child(2)").textContent = message;
    item.querySelector(".cc-toast-close").addEventListener("click", function () { item.remove(); });
    stack.appendChild(item);
    setTimeout(function () {
      item.style.opacity = "0";
      item.style.transition = "opacity 200ms ease";
      setTimeout(function () { item.remove(); }, 220);
    }, 4500);
  };

  function initServerMessageToasts() {
    document.querySelectorAll("main .msg-ok, main .msg-error").forEach(function (el) {
      var txt = (el.textContent || "").trim();
      if (!txt || el.offsetParent === null) return;
      var kind = el.classList.contains("msg-error") ? "err" : "ok";
      window.ccToast(txt, kind);
    });
  }

  function initWorkspaceShell() {
    var path = (window.location.pathname || "/").toLowerCase();
    var sidebar = document.getElementById("workspaceSidebar");
    var hasRoleLinks = sidebar && sidebar.querySelectorAll("a[data-role-link='1']").length > 0;

    if (hasRoleLinks) {
      document.body.classList.add("has-role");
      var firstRoleLink = sidebar.querySelector("a[data-role-link='1']");
      var jumpBtn = document.getElementById("btnConsoleJump");
      if (jumpBtn && firstRoleLink) {
        jumpBtn.setAttribute("href", firstRoleLink.getAttribute("href"));
      }
    }

    var isConsoleRoute = path.indexOf("/customer/") === 0 ||
                         path.indexOf("/admin/") === 0 ||
                         path.indexOf("/tech/") === 0 ||
                         path === "/" || path === "/default.aspx" ||
                         path === "/status.aspx" || path === "/compare.aspx" ||
                         path === "/guide.aspx" || path === "/help.aspx" ||
                         path === "/account/changepassword.aspx";
    if (isConsoleRoute && hasRoleLinks) {
      document.body.classList.add("is-console");
    }

    var allNavLinks = document.querySelectorAll("header.top nav.top-nav a, #workspaceSidebar a");
    var activeLabel = "";
    allNavLinks.forEach(function (a) {
      var href = (a.getAttribute("href") || "").split("#")[0].toLowerCase();
      if (!href) return;
      var matched = path === href || (path === "/" && href === "/default.aspx");
      if (matched) {
        a.classList.add("nav-active");
        if (!activeLabel) activeLabel = (a.textContent || "").trim();
      }
    });

    var userLabel = document.querySelector('[id$="lblUser"]');
    var avatar = document.getElementById("userAvatar");
    var chip = document.querySelector('[id$="lnkUserChip"]');
    if (userLabel && chip) {
      var raw = (userLabel.textContent || "").replace(/\s*·\s*$/, "").trim();
      if (raw) {
        userLabel.textContent = raw;
        if (avatar) avatar.textContent = raw.charAt(0).toUpperCase();
      } else {
        chip.style.display = "none";
      }
    }
  }

  function initDrawer() {
    var btn = document.getElementById("btnMobileMenu");
    var sidebar = document.getElementById("workspaceSidebar");
    var backdrop = document.getElementById("drawerBackdrop");
    if (!btn || !sidebar || !backdrop) return;

    // Gắn tooltip tên mục cho icon khi thanh bên thu gọn (kiểu VisionCleanse)
    sidebar.querySelectorAll("a").forEach(function (a) {
      if (!a.getAttribute("title")) {
        var label = (a.textContent || "").trim();
        if (label) a.setAttribute("title", label);
      }
    });

    function isDesktop() {
      return window.innerWidth > 960;
    }

    function syncButtonState() {
      if (isDesktop()) {
        var collapsed = document.documentElement.getAttribute("data-sidebar") === "collapsed";
        var msg = collapsed ? "Mở rộng thanh bên" : "Thu gọn thanh bên";
        btn.setAttribute("title", msg);
        btn.setAttribute("aria-label", msg);
        btn.setAttribute("aria-expanded", collapsed ? "false" : "true");
      } else {
        var open = sidebar.classList.contains("drawer-open");
        var msgM = open ? "Đóng menu điều hướng" : "Mở menu điều hướng";
        btn.setAttribute("title", msgM);
        btn.setAttribute("aria-label", msgM);
        btn.setAttribute("aria-expanded", open ? "true" : "false");
      }
    }

    function toggleDrawer(open) {
      sidebar.classList.toggle("drawer-open", open);
      backdrop.classList.toggle("open", open);
      syncButtonState();
    }

    function toggleCollapse() {
      var collapsed = document.documentElement.getAttribute("data-sidebar") === "collapsed";
      if (collapsed) {
        document.documentElement.removeAttribute("data-sidebar");
        try { localStorage.setItem("cloudcampus-sidebar-collapsed", "0"); } catch (e) { }
      } else {
        document.documentElement.setAttribute("data-sidebar", "collapsed");
        try { localStorage.setItem("cloudcampus-sidebar-collapsed", "1"); } catch (e) { }
      }
      syncButtonState();
    }

    syncButtonState();
    btn.addEventListener("click", function () {
      if (isDesktop()) {
        toggleCollapse();
      } else {
        toggleDrawer(!sidebar.classList.contains("drawer-open"));
      }
    });
    backdrop.addEventListener("click", function () { toggleDrawer(false); });
    window.addEventListener("resize", syncButtonState);
    document.addEventListener("keydown", function (e) {
      if (e.key === "Escape") toggleDrawer(false);
    });
  }

  function initCommandPalette() {
    var backdrop = document.getElementById("cmdBackdrop");
    var input = document.getElementById("cmdInput");
    var list = document.getElementById("cmdList");
    var trigger = document.getElementById("btnCmdOpen");
    if (!backdrop || !input || !list) return;

    var items = [];
    var seen = {};
    document.querySelectorAll("header.top nav.top-nav a, #workspaceSidebar a").forEach(function (a) {
      var href = a.getAttribute("href");
      var text = (a.textContent || "").trim();
      if (!href || !text || seen[href]) return;
      seen[href] = true;
      var group = a.getAttribute("data-group") || "Điều hướng";
      items.push({ label: text, href: href, group: group, search: foldVi(text + " " + group + " " + href) });
    });
    items.push({
      label: "Chuyển giao diện Sáng / Tối",
      action: function () { window.ccToggleTheme(); },
      group: "Hệ thống",
      search: "chuyen giao dien sang toi dark light theme"
    });

    var filtered = items.slice();
    var activeIdx = 0;

    function render() {
      list.innerHTML = "";
      if (!filtered.length) {
        list.innerHTML = '<div class="empty-note" style="padding:18px">Không tìm thấy trang phù hợp.</div>';
        return;
      }
      filtered.forEach(function (item, idx) {
        var btn = document.createElement("button");
        btn.type = "button";
        btn.className = "cmd-item" + (idx === activeIdx ? " active" : "");
        var lbl = document.createElement("span");
        lbl.textContent = item.label;
        var sub = document.createElement("span");
        sub.className = "cmd-item-sub";
        sub.textContent = item.group;
        btn.appendChild(lbl);
        btn.appendChild(sub);
        btn.addEventListener("click", function () { execute(item); });
        list.appendChild(btn);
      });
    }

    function execute(item) {
      close();
      if (item.action) item.action();
      else if (item.href) window.location.href = item.href;
    }

    function open() {
      backdrop.classList.add("open");
      input.value = "";
      filtered = items.slice();
      activeIdx = 0;
      render();
      setTimeout(function () { input.focus(); }, 20);
    }

    function close() { backdrop.classList.remove("open"); }

    if (trigger) trigger.addEventListener("click", open);
    backdrop.addEventListener("click", function (e) { if (e.target === backdrop) close(); });

    input.addEventListener("input", function () {
      var q = foldVi(input.value.trim());
      filtered = q ? items.filter(function (it) { return it.search.indexOf(q) !== -1; }) : items.slice();
      activeIdx = 0;
      render();
    });

    input.addEventListener("keydown", function (e) {
      if (e.key === "ArrowDown") {
        e.preventDefault();
        activeIdx = (activeIdx + 1) % Math.max(1, filtered.length);
        render();
      } else if (e.key === "ArrowUp") {
        e.preventDefault();
        activeIdx = (activeIdx - 1 + filtered.length) % Math.max(1, filtered.length);
        render();
      } else if (e.key === "Enter" && filtered[activeIdx]) {
        e.preventDefault();
        execute(filtered[activeIdx]);
      } else if (e.key === "Escape") {
        close();
      }
    });

    document.addEventListener("keydown", function (e) {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        if (backdrop.classList.contains("open")) close();
        else open();
      } else if (e.key === "Escape" && backdrop.classList.contains("open")) {
        close();
      }
    });
  }

  // Trích văn bản sạch của ô bảng (hỗ trợ cả <input>, <select>, checkbox bên trong ô)
  function cellValue(td) {
    if (!td) return "";
    var sel = td.querySelector("select");
    if (sel) {
      var opt = sel.options[sel.selectedIndex];
      return opt ? (opt.text || "").trim() : "";
    }
    var inp = td.querySelector('input[type="text"], input[type="number"], input[type="email"]');
    if (inp) return (inp.value || "").trim();
    var chk = td.querySelector('input[type="checkbox"]');
    if (chk) return chk.checked ? "Có" : "Không";
    return (td.textContent || "").replace(/\s+/g, " ").trim();
  }

  // Bảo vệ chống CSV injection khi xuất file mở bằng Excel
  function csvCell(val) {
    var s = String(val == null ? "" : val).replace(/\r?\n/g, " ");
    if (/^[\s\uFEFF\u200B-\u200D]*[=+\-@\t\r|＝＋－＠｜]/.test(s)) s = "'" + s;
    return '"' + s.replace(/"/g, '""') + '"';
  }

  // Tự động gắn tìm kiếm nhanh, lọc theo từng cột, Xuất CSV & Xuất báo cáo cho mọi bảng dữ liệu
  function initTableInstantFilters() {
    var pageTitle = "";
    var h = document.querySelector("main.app-main h2, main.app-main h1");
    if (h) pageTitle = (h.textContent || "").replace(/\?$/, "").trim();

    document.querySelectorAll("table.data").forEach(function (table) {
      var wrap = table.closest(".table-wrap") || table.parentNode;
      if (!wrap || wrap.querySelector('.cc-table-tools[data-for="' + (table.id || "tbl") + '"]')) return;
      if (table.previousElementSibling && table.previousElementSibling.classList.contains("cc-table-tools")) return;
      var allRows = Array.prototype.slice.call(table.querySelectorAll("tr"));
      if (!allRows.length) return;
      var headerRow = allRows.find(function (tr) { return tr.querySelectorAll("th").length > 0; });
      if (!headerRow) return;
      var dataRows = allRows.filter(function (tr) { return tr !== headerRow && tr.querySelectorAll("td").length > 0 && !(tr.querySelectorAll("td").length === 1 && tr.querySelector("td").colSpan > 1); });

      var ths = Array.prototype.slice.call(headerRow.querySelectorAll("th"));
      var colMeta = ths.map(function (th, idx) {
        var text = (th.textContent || "").replace(/\s+/g, " ").trim();
        var isAction = /^(thao tác|xóa|xử lý|quản trị máy)$/i.test(text) || text === "";
        return { idx: idx, label: text || ("Cột " + (idx + 1)), isAction: isAction };
      });
      var exportCols = colMeta.filter(function (c) { return !c.isAction; });
      var exportHeaders = exportCols.map(function (c) { return c.label; });

      var tools = document.createElement("div");
      tools.className = "cc-table-tools no-print";
      if (table.id) tools.setAttribute("data-for", table.id);
      tools.innerHTML =
        '<div class="cc-table-search">' + ICONS.search +
        '<input type="text" placeholder="Lọc nhanh toàn bảng..." aria-label="Lọc nhanh toàn bảng" /></div>' +
        '<div class="cc-table-btns">' +
          '<button type="button" class="cc-tbl-btn" data-act="toggle-cols" title="Bật/tắt lọc theo từng cột">Lọc cột</button>' +
          '<button type="button" class="cc-tbl-btn" data-act="csv" title="Xuất các dòng đang hiển thị ra Excel (.csv)">Xuất CSV</button>' +
          '<button type="button" class="cc-tbl-btn cc-tbl-btn-primary" data-act="report" title="Mở bản báo cáo in / lưu PDF">Xuất báo cáo</button>' +
          '<span class="cc-table-count">' + dataRows.length + ' dòng</span>' +
        '</div>';
      table.parentNode.insertBefore(tools, table);

      // Tạo hàng lọc theo từng cột (ẩn mặc định để giao diện gọn sạch)
      var filterRow = document.createElement("tr");
      filterRow.className = "cc-col-filter-row no-print";
      filterRow.style.display = "none";
      var colInputs = [];
      colMeta.forEach(function (c) {
        var td = document.createElement("th");
        if (!c.isAction) {
          var ci = document.createElement("input");
          ci.type = "text";
          ci.className = "cc-col-filter-inp";
          ci.placeholder = "Lọc " + c.label + "...";
          ci.setAttribute("aria-label", "Lọc theo cột " + c.label);
          td.appendChild(ci);
          colInputs.push({ idx: c.idx, inp: ci });
        }
        filterRow.appendChild(td);
      });
      headerRow.parentNode.insertBefore(filterRow, headerRow.nextSibling);

      var globalInp = tools.querySelector("input");
      var counter = tools.querySelector(".cc-table-count");

      function getFilteredRows() {
        var q = foldVi(globalInp.value.trim());
        var colFilters = colInputs
          .map(function (ci) { return { idx: ci.idx, q: foldVi(ci.inp.value.trim()) }; })
          .filter(function (f) { return f.q.length > 0; });

        return dataRows.filter(function (tr) {
          var tds = tr.querySelectorAll("td");
          if (q) {
            var rowText = colMeta.map(function (c) { return cellValue(tds[c.idx]); }).join(" ");
            if (foldVi(rowText).indexOf(q) === -1) return false;
          }
          for (var i = 0; i < colFilters.length; i++) {
            var f = colFilters[i];
            if (foldVi(cellValue(tds[f.idx])).indexOf(f.q) === -1) return false;
          }
          return true;
        });
      }

      function applyFilter() {
        var shownSet = getFilteredRows();
        dataRows.forEach(function (tr) {
          tr.style.display = shownSet.indexOf(tr) !== -1 ? "" : "none";
        });
        counter.textContent = shownSet.length === dataRows.length
          ? dataRows.length + " dòng"
          : shownSet.length + " / " + dataRows.length + " dòng";
      }

      globalInp.addEventListener("input", applyFilter);
      colInputs.forEach(function (ci) { ci.inp.addEventListener("input", applyFilter); });

      var btnToggle = tools.querySelector('[data-act="toggle-cols"]');
      btnToggle.addEventListener("click", function () {
        var open = filterRow.style.display === "none";
        filterRow.style.display = open ? "" : "none";
        btnToggle.classList.toggle("active", open);
        if (open && colInputs.length) colInputs[0].inp.focus();
      });

      tools.querySelector('[data-act="csv"]').addEventListener("click", function () {
        var visible = getFilteredRows();
        var mappedTable = { headers: exportHeaders, idxs: exportCols.map(function (c) { return c.idx; }) };
        var lines = [mappedTable.headers.map(csvCell).join(",")];
        visible.forEach(function (tr) {
          var tds = tr.querySelectorAll("td");
          lines.push(mappedTable.idxs.map(function (idx) { return csvCell(cellValue(tds[idx])); }).join(","));
        });
        var csv = "\uFEFF" + lines.join("\r\n");
        var blob = new Blob([csv], { type: "text/csv;charset=utf-8;" });
        var url = URL.createObjectURL(blob);
        var a = document.createElement("a");
        var slug = foldVi(pageTitle || "cloudcampus").replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "") || "baocao";
        var stamp = new Date().toISOString().slice(0, 10).replace(/-/g, "");
        a.href = url;
        a.download = slug + "-" + stamp + ".csv";
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
        window.ccToast("Đã xuất " + visible.length + " dòng ra file CSV!", "ok");
      });

      tools.querySelector('[data-act="report"]').addEventListener("click", function () {
        var visible = getFilteredRows();
        var idxs = exportCols.map(function (c) { return c.idx; });
        var w = window.open("", "_blank", "width=1024,height=720");
        if (!w) {
          window.ccToast("Trình duyệt đang chặn popup — hãy cho phép để xuất báo cáo.", "err");
          return;
        }
        var esc = function (s) {
          return String(s == null ? "" : s).replace(/[&<>"']/g, function (c) {
            return ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c];
          });
        };
        var thead = "<tr>" + exportHeaders.map(function (lb) { return "<th>" + esc(lb) + "</th>"; }).join("") + "</tr>";
        var tbody = visible.map(function (tr) {
          var tds = tr.querySelectorAll("td");
          return "<tr>" + idxs.map(function (idx) { return "<td>" + esc(cellValue(tds[idx])) + "</td>"; }).join("") + "</tr>";
        }).join("");
        var reportTitle = pageTitle || "Báo cáo CloudCampus";
        var now = new Date().toLocaleString("vi-VN");
        var html =
          '<!DOCTYPE html><html lang="vi"><head><meta charset="utf-8" /><title>' + esc(reportTitle) + '</title>' +
          '<style>body{font-family:Inter,Arial,sans-serif;padding:24px;color:#0f172a}' +
          '.hd{display:flex;align-items:center;justify-content:space-between;border-bottom:2px solid #3D60BF;padding-bottom:12px;margin-bottom:18px}' +
          '.hd img{height:52px}h1{font-size:18px;margin:0}p{font-size:12px;color:#475569;margin:4px 0 0}' +
          'table{width:100%;border-collapse:collapse;font-size:12.5px}th,td{border:1px solid #cbd5e1;padding:8px 10px;text-align:left}' +
          'th{background:#f1f5f9;font-weight:700;text-transform:uppercase;font-size:11px}tr:nth-child(even) td{background:#f8fafc}' +
          '@media print{body{padding:0}}</style></head><body>' +
          '<div class="hd"><img src="/Content/images/logo-full.png?v=1" alt="CloudCampus" />' +
          '<div style="text-align:right"><h1>' + esc(reportTitle) + '</h1><p>Ngày xuất: ' + esc(now) + ' · ' + visible.length + ' dòng</p></div></div>' +
          '<table><thead>' + thead + '</thead><tbody>' + tbody + '</tbody></table>' +
          '<script>window.onload=function(){window.print();};<\/script></body></html>';
        w.document.open();
        w.document.write(html);
        w.document.close();
      });
    });
  }

  function initSpotlight() {
    if (!window.matchMedia || !window.matchMedia("(hover: hover)").matches) return;
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    document.querySelectorAll(".card, .bento-tile").forEach(function (el) {
      var raf = 0;
      el.addEventListener("pointermove", function (e) {
        if (raf) return;
        raf = window.requestAnimationFrame(function () {
          var rect = el.getBoundingClientRect();
          el.style.setProperty("--mx", (e.clientX - rect.left) + "px");
          el.style.setProperty("--my", (e.clientY - rect.top) + "px");
          raf = 0;
        });
      }, { passive: true });
    });
  }

  function initPasswordToggles() {
    document.querySelectorAll('input[type="password"]').forEach(function (inp) {
      if (inp.parentElement && inp.parentElement.classList.contains("pw-wrap")) return;
      var wrap = document.createElement("div");
      wrap.className = "pw-wrap";
      inp.parentNode.insertBefore(wrap, inp);
      wrap.appendChild(inp);

      var btn = document.createElement("button");
      btn.type = "button";
      btn.className = "pw-toggle";
      btn.setAttribute("aria-label", "Hiện hoặc ẩn mật khẩu");
      btn.innerHTML = ICONS.eye;
      btn.addEventListener("click", function () {
        var show = inp.type === "password";
        inp.type = show ? "text" : "password";
        btn.innerHTML = show ? ICONS.eyeOff : ICONS.eye;
      });
      wrap.appendChild(btn);
    });
  }

  function initCopyButtons() {
    document.querySelectorAll(".console-box").forEach(function (box) {
      if (box.querySelector(".copy-btn")) return;
      var btn = document.createElement("button");
      btn.type = "button";
      btn.className = "copy-btn";
      btn.textContent = "Sao chép";
      btn.addEventListener("click", function () {
        var clone = box.cloneNode(true);
        clone.querySelectorAll(".copy-btn").forEach(function (b) { b.remove(); });
        var text = (clone.innerText || clone.textContent || "").trim();
        window.ccCopyText(text, "lệnh console");
        btn.textContent = "Đã chép";
        setTimeout(function () { btn.textContent = "Sao chép"; }, 1600);
      });
      box.appendChild(btn);
    });
  }

  function initProgressAndScrollTop() {
    var bar = document.createElement("div");
    bar.className = "cc-progress";
    document.body.appendChild(bar);

    document.addEventListener("click", function (e) {
      if (e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
      var a = e.target && e.target.closest ? e.target.closest("a[href]") : null;
      if (!a || a.hasAttribute("download")) return;
      var href = a.getAttribute("href") || "";
      if (href.indexOf("#") === 0 || href.indexOf("javascript:") === 0 || a.target === "_blank") return;
      bar.style.opacity = "1";
      bar.style.width = "72%";
    });

    window.addEventListener("pageshow", function () {
      bar.style.opacity = "0";
      bar.style.width = "0%";
    });

    var topBtn = document.createElement("button");
    topBtn.type = "button";
    topBtn.className = "cc-top-btn";
    topBtn.setAttribute("aria-label", "Lên đầu trang");
    topBtn.innerHTML = ICONS.up;
    topBtn.addEventListener("click", function () {
      window.scrollTo({ top: 0, behavior: "smooth" });
    });
    document.body.appendChild(topBtn);

    window.addEventListener("scroll", function () {
      topBtn.classList.toggle("show", window.scrollY > 360);
    }, { passive: true });
  }

  function initNeuralCanvas() {
    var canvas = document.getElementById("ccNetCanvas");
    if (!canvas || !canvas.getContext) return;
    if (window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    var ctx = canvas.getContext("2d");
    var width = window.innerWidth;
    var height = window.innerHeight;
    var dpr = Math.min(window.devicePixelRatio || 1, 2);
    var linkDist = 140;
    var mouseRadius = 200;
    var nodes = [];
    var mouse = { x: -9999, y: -9999, active: false };

    function build() {
      width = window.innerWidth;
      height = window.innerHeight;
      dpr = Math.min(window.devicePixelRatio || 1, 2);
      canvas.width = Math.floor(width * dpr);
      canvas.height = Math.floor(height * dpr);
      canvas.style.width = width + "px";
      canvas.style.height = height + "px";
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      var count = Math.min(72, Math.max(28, Math.floor((width * height) / 20000)));
      nodes = [];
      for (var i = 0; i < count; i++) {
        nodes.push({
          x: Math.random() * width,
          y: Math.random() * height,
          vx: (Math.random() - 0.5) * 0.42,
          vy: (Math.random() - 0.5) * 0.42,
          r: 2 + Math.random() * 1.6,
          energy: 0
        });
      }
    }

    build();
    var spot = document.getElementById("ccCursorSpot");

    window.addEventListener("mousemove", function (e) {
      mouse.x = e.clientX;
      mouse.y = e.clientY;
      mouse.active = true;
      if (spot) {
        spot.style.transform = "translate3d(" + (e.clientX - 210) + "px," + (e.clientY - 210) + "px,0)";
        spot.style.opacity = "1";
      }
    }, { passive: true });
    document.addEventListener("mouseleave", function () {
      mouse.active = false;
      if (spot) spot.style.opacity = "0";
    });
    window.addEventListener("resize", build);

    function tick() {
      ctx.clearRect(0, 0, width, height);
      var isDark = document.documentElement.getAttribute("data-theme") === "dark";
      for (var i = 0; i < nodes.length; i++) {
        var n = nodes[i];
        n.x += n.vx;
        n.y += n.vy;
        if (n.x < 0 || n.x > width) n.vx *= -1;
        if (n.y < 0 || n.y > height) n.vy *= -1;
        var target = 0;
        if (mouse.active) {
          var d = Math.hypot(n.x - mouse.x, n.y - mouse.y);
          if (d < mouseRadius) {
            var p = 1 - d / mouseRadius;
            target = p * p * (3 - 2 * p);
          }
        }
        n.energy += (target - n.energy) * 0.12;
      }

      for (var aIdx = 0; aIdx < nodes.length; aIdx++) {
        var a = nodes[aIdx];
        for (var bIdx = aIdx + 1; bIdx < nodes.length; bIdx++) {
          var b = nodes[bIdx];
          var dist = Math.hypot(a.x - b.x, a.y - b.y);
          if (dist < linkDist) {
            var fade = 1 - dist / linkDist;
            var e = Math.max(a.energy, b.energy);
            ctx.beginPath();
            ctx.moveTo(a.x, a.y);
            ctx.lineTo(b.x, b.y);
            if (e > 0.04) {
              ctx.strokeStyle = "rgba(14,165,233," + (fade * (0.2 + e * 0.62)).toFixed(3) + ")";
              ctx.lineWidth = 0.7 + e * 1.2;
            } else {
              ctx.strokeStyle = isDark
                ? "rgba(148,163,184," + (fade * 0.14).toFixed(3) + ")"
                : "rgba(148,163,184," + (fade * 0.22).toFixed(3) + ")";
              ctx.lineWidth = 0.7;
            }
            ctx.stroke();
          }
        }
        if (mouse.active && a.energy > 0.05) {
          ctx.beginPath();
          ctx.moveTo(a.x, a.y);
          ctx.lineTo(mouse.x, mouse.y);
          ctx.strokeStyle = "rgba(2,132,199," + (a.energy * 0.42).toFixed(3) + ")";
          ctx.lineWidth = 0.6 + a.energy * 1.1;
          ctx.stroke();
        }
      }

      for (var k = 0; k < nodes.length; k++) {
        var nd = nodes[k];
        var rad = nd.r * (1 + nd.energy * 1.05);
        if (nd.energy > 0.05) {
          ctx.beginPath();
          ctx.arc(nd.x, nd.y, rad * 2.1, 0, Math.PI * 2);
          ctx.fillStyle = "rgba(14,165,233," + (nd.energy * 0.16).toFixed(3) + ")";
          ctx.fill();
          ctx.beginPath();
          ctx.arc(nd.x, nd.y, rad, 0, Math.PI * 2);
          ctx.fillStyle = "rgba(2,132,199," + (0.45 + nd.energy * 0.5).toFixed(3) + ")";
          ctx.fill();
        } else {
          ctx.beginPath();
          ctx.arc(nd.x, nd.y, rad, 0, Math.PI * 2);
          ctx.fillStyle = isDark ? "rgba(148,163,184,0.22)" : "rgba(148,163,184,0.34)";
          ctx.fill();
        }
      }
      window.requestAnimationFrame(tick);
    }
    window.requestAnimationFrame(tick);
  }

  function initScrollReveal() {
    var items = document.querySelectorAll(".vc-reveal");
    if (!items.length) return;
    if (typeof IntersectionObserver === "undefined") {
      items.forEach(function (el) { el.classList.add("vc-visible"); });
      return;
    }
    var io = new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (entry.isIntersecting) {
          entry.target.classList.add("vc-visible");
          io.unobserve(entry.target);
        }
      });
    }, { threshold: 0.1, rootMargin: "0px 0px -30px 0px" });
    items.forEach(function (el) { io.observe(el); });
  }

  function initProgressiveHelp() {
    var path = (window.location.pathname || "").toLowerCase();
    // Giữ nguyên nội dung trên 2 trang tài liệu chuyên biệt
    if (path === "/guide.aspx" || path === "/help.aspx") return;
    var main = document.querySelector("main.app-main");
    if (!main) return;

    var blocks = [];
    main.querySelectorAll(".page-head > p, .warn-box, .note-box").forEach(function (el) {
      if (el.matches('#MainContent_pnlMaintenance, [id$="pnlMaintenance"], .warn-box-persistent')) return;
      if (el.closest('#MainContent_pnlMaintenance, [id$="pnlMaintenance"], .warn-box-persistent')) return;
      var text = (el.textContent || "").trim();
      if (!text) return;
      // Chỉ giữ lại nếu là khối hướng dẫn / cảnh báo giới hạn demo / mô tả tiêu đề
      var isWarn = el.classList.contains("warn-box");
      blocks.push({ html: el.innerHTML, isWarn: isWarn });
      el.classList.add("cc-help-hidden");
    });

    if (!blocks.length) return;

    var heading = main.querySelector(".page-head h2, .page-head h1, h2");
    if (!heading) return;

    var btn = document.createElement("button");
    btn.type = "button";
    btn.className = "cc-help-btn";
    btn.textContent = "?";
    btn.title = "Hướng dẫn & lưu ý";
    btn.setAttribute("aria-label", "Mở cửa sổ hướng dẫn trang này");
    heading.classList.add("cc-heading-with-help");
    heading.appendChild(btn);

    var backdrop = document.createElement("div");
    backdrop.className = "cc-help-backdrop";
    backdrop.setAttribute("role", "dialog");
    backdrop.setAttribute("aria-modal", "true");
    backdrop.setAttribute("aria-label", "Hướng dẫn & lưu ý");

    var bodyHtml = blocks.map(function (b) {
      return '<div class="cc-help-item' + (b.isWarn ? ' warn' : '') + '">' + b.html + '</div>';
    }).join("");

    backdrop.innerHTML =
      '<div class="cc-help-dialog">' +
        '<div class="cc-help-head">' +
          '<strong>Hướng dẫn &amp; lưu ý</strong>' +
          '<button type="button" class="cc-help-close" aria-label="Đóng">×</button>' +
        '</div>' +
        '<div class="cc-help-body">' + bodyHtml + '</div>' +
      '</div>';

    document.body.appendChild(backdrop);

    function open() { backdrop.classList.add("open"); }
    function close() { backdrop.classList.remove("open"); }

    btn.addEventListener("click", open);
    backdrop.querySelector(".cc-help-close").addEventListener("click", close);
    backdrop.addEventListener("click", function (e) { if (e.target === backdrop) close(); });
    document.addEventListener("keydown", function (e) {
      if (e.key === "Escape" && backdrop.classList.contains("open")) close();
    });
  }

  function boot() {
    updateThemeButton();
    initWorkspaceShell();
    initDrawer();
    initCommandPalette();
    initTableInstantFilters();
    initSpotlight();
    initPasswordToggles();
    initCopyButtons();
    initServerMessageToasts();
    initProgressAndScrollTop();
    initNeuralCanvas();
    initScrollReveal();
    initProgressiveHelp();
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", boot);
  } else {
    boot();
  }
})();
