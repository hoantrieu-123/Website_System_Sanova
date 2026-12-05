// SANOVA Web quản trị — tiện ích nhỏ phía trình duyệt. Mọi chức năng vẫn chạy khi tắt JavaScript
// (biểu mẫu gửi về máy chủ, hộp thoại do máy chủ dựng sẵn); tệp này chỉ làm thao tác nhanh và gọn hơn.
(function () {
  "use strict";

  // Bộ lọc tự gửi khi đổi lựa chọn (ô chọn kho, trạng thái, ngày…).
  document.addEventListener("change", function (e) {
    var el = e.target;
    if (el && el.matches && el.matches("[data-autosubmit]") && el.form) {
      if (el.form.requestSubmit) el.form.requestSubmit(); else el.form.submit();
    }
  });

  // Dòng bảng bấm được: mở chi tiết, trừ khi bấm vào liên kết/nút trong dòng.
  document.addEventListener("click", function (e) {
    var t = e.target;
    if (!t || !t.closest) return;
    if (t.closest("a, button, input, select, label, summary, textarea")) return;
    var pick = t.closest("td.pick");
    if (pick) {
      var box = pick.querySelector("input[type=checkbox]");
      if (box) box.click();
      return;
    }
    var row = t.closest("tr[data-href]");
    if (row) window.location.href = row.getAttribute("data-href");
  });

  // Chọn nhiều dòng để xóa (danh sách phiếu, box): ô "chọn cả trang" ở đầu bảng; nút Xóa hiện số dòng đã chọn và tắt khi chưa chọn dòng nào.
  // Không có JavaScript: ô chọn cả trang ẩn, nút luôn bấm được (chưa chọn gì thì hộp thoại nhắc).
  if (document.getElementById("bulk")) {
    var picks = function () { return Array.prototype.slice.call(document.querySelectorAll('input[type=checkbox][form="bulk"]')); };
    var all = document.querySelector("[data-check-all]");
    var showPicked = function () {
      var list = picks();
      var n = list.filter(function (c) { return c.checked; }).length;
      if (all) {
        all.checked = n > 0 && n === list.length;
        all.indeterminate = n > 0 && n < list.length;
      }
      document.querySelectorAll("[data-bulk-button]").forEach(function (b) {
        b.disabled = n === 0;
        var count = b.querySelector("[data-bulk-count]");
        if (count) count.textContent = n > 0 ? " (" + n + ")" : "";
      });
    };
    if (all) {
      all.closest("label").hidden = false;
      all.addEventListener("change", function () {
        picks().forEach(function (c) { c.checked = all.checked; });
        showPicked();
      });
    }
    document.addEventListener("change", function (e) {
      if (e.target && e.target.matches && e.target.matches('input[type=checkbox][form="bulk"]')) showPicked();
    });
    showPicked();
  }

  // Thông báo ngắn tự ẩn.
  var toast = document.querySelector("[data-toast]");
  if (toast) setTimeout(function () { toast.hidden = true; }, 6000);

  // Biểu mẫu có thay đổi chưa lưu: hỏi trước khi đóng hộp thoại.
  document.querySelectorAll("form[data-dirty-guard]").forEach(function (form) {
    var initial = new URLSearchParams(new FormData(form)).toString();
    form.addEventListener("submit", function () { form.dataset.submitting = "1"; });
    form.querySelectorAll("[data-cancel]").forEach(function (link) {
      link.addEventListener("click", function (e) {
        var now = new URLSearchParams(new FormData(form)).toString();
        if (now !== initial && !window.confirm("Bỏ các thay đổi chưa lưu?")) e.preventDefault();
      });
    });
  });

  // Bảng bật lên ở thanh trên cùng (thông báo, tài khoản): mở bảng này thì đóng bảng kia, bấm ra ngoài thì đóng.
  var pops = Array.prototype.slice.call(document.querySelectorAll("details.pop"));
  pops.forEach(function (d) {
    d.addEventListener("toggle", function () {
      if (d.open) pops.forEach(function (o) { if (o !== d) o.open = false; });
    });
  });
  document.addEventListener("click", function (e) {
    pops.forEach(function (d) { if (d.open && !d.contains(e.target)) d.open = false; });
  });

  // Esc: đóng bảng bật lên đang mở (trả con trỏ về nút mở), nếu không thì đóng hộp thoại (đi theo liên kết Hủy).
  document.addEventListener("keydown", function (e) {
    if (e.key !== "Escape") return;
    var pop = document.querySelector("details.pop[open]");
    if (pop) {
      pop.open = false;
      var summary = pop.querySelector("summary");
      if (summary) summary.focus();
      return;
    }
    var cancel = document.querySelector(".modal-backdrop [data-cancel]");
    if (cancel) cancel.click();
  });

  // Chống bấm gửi hai lần.
  document.addEventListener("submit", function (e) {
    var form = e.target;
    if (!form || form.method.toLowerCase() !== "post") return;
    form.querySelectorAll("button[type=submit]").forEach(function (b) {
      if (b.dataset.busyText) b.textContent = b.dataset.busyText;
      b.setAttribute("aria-disabled", "true");
    });
  });

  // In nhãn QR / báo cáo.
  document.querySelectorAll("[data-print]").forEach(function (b) {
    b.addEventListener("click", function () { window.print(); });
  });

  // Hiện/ẩn mật khẩu ở màn đăng nhập.
  document.querySelectorAll("[data-toggle-password]").forEach(function (b) {
    b.addEventListener("click", function () {
      var input = document.getElementById(b.getAttribute("data-toggle-password"));
      if (!input) return;
      var show = input.type === "password";
      input.type = show ? "text" : "password";
      b.setAttribute("aria-label", show ? "Ẩn mật khẩu" : "Hiện mật khẩu");
    });
  });

  // Chân trang: báo khi múi giờ máy người dùng khác múi giờ kho.
  var tz = document.querySelector("[data-tz]");
  if (tz && window.Intl && Intl.DateTimeFormat) {
    try {
      var mine = Intl.DateTimeFormat().resolvedOptions().timeZone;
      if (mine && mine !== tz.getAttribute("data-tz")) tz.textContent += " · máy bạn đang ở " + mine;
    } catch (err) { /* trình duyệt cũ: bỏ qua */ }
  }

  // Khối tự làm mới (ví dụ thẻ Thiết bị ở trang Tiếp nhận): <section id="..." data-live-src="/url" data-live-every="30">.
  // Chỉ chạy khi tab đang hiển thị; phiên hết hạn (bị chuyển tới trang đăng nhập) hoặc lỗi mạng thì giữ nội dung cũ.
  document.querySelectorAll("[data-live-src][id]").forEach(function (el) {
    var id = el.id, src = el.getAttribute("data-live-src");
    var every = Math.max(10, parseInt(el.getAttribute("data-live-every"), 10) || 30) * 1000;
    var busy = false;
    function refresh() {
      if (busy || document.hidden || !window.fetch || !window.DOMParser) return;
      busy = true;
      fetch(src, { credentials: "same-origin", cache: "no-store", headers: { "X-Requested-With": "fetch" } })
        .then(function (r) { return r.ok && !r.redirected ? r.text() : null; })
        .then(function (html) {
          if (!html) return;
          var next = new DOMParser().parseFromString(html, "text/html").getElementById(id);
          var cur = document.getElementById(id);
          if (next && cur) cur.replaceWith(next);
        })
        .catch(function () { /* mất mạng: thử lại lần sau */ })
        .then(function () { busy = false; });
    }
    setInterval(refresh, every);
    document.addEventListener("visibilitychange", function () { if (!document.hidden) refresh(); });
  });

  // Hộp thoại mở: đưa con trỏ vào ô lỗi đầu tiên, hoặc ô nhập đầu tiên.
  var modal = document.querySelector(".modal-backdrop .modal");
  if (modal) {
    var first = modal.querySelector(".field.invalid input, .field.invalid select") ||
      modal.querySelector("input:not([type=hidden]):not([disabled]), select, textarea");
    if (first) first.focus();
  }
})();
