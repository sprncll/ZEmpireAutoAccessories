/* The Angelicum — shared layout and page rendering.
   Content lives in data.js; you should not need to edit this file. */
(function () {
  "use strict";

  var SITE = window.SITE, VOLUMES = window.VOLUMES || [], STAFF = window.STAFF;

  /* ---------- helpers ---------- */
  function esc(s) {
    return String(s == null ? "" : s)
      .replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;").replace(/'/g, "&#39;");
  }
  function roman(n) {
    var map = [[1000,"M"],[900,"CM"],[500,"D"],[400,"CD"],[100,"C"],[90,"XC"],[50,"L"],[40,"XL"],[10,"X"],[9,"IX"],[5,"V"],[4,"IV"],[1,"I"]], r = "";
    map.forEach(function (p) { while (n >= p[0]) { r += p[1]; n -= p[0]; } });
    return r;
  }
  function param(name) { return new URLSearchParams(location.search).get(name); }
  function $(sel) { return document.querySelector(sel); }
  function slugSection(s) { return String(s).toLowerCase().replace(/[^a-z]+/g, "-"); }

  function allIssues() {
    var list = [];
    VOLUMES.forEach(function (v) {
      v.issues.forEach(function (i) { list.push({ vol: v, iss: i }); });
    });
    list.sort(function (a, b) { return (b.vol.volume - a.vol.volume) || (b.iss.issue - a.iss.issue); });
    return list;
  }
  function allArticles() {
    var list = [];
    allIssues().forEach(function (x) {
      x.iss.articles.forEach(function (a) { list.push({ vol: x.vol, iss: x.iss, art: a }); });
    });
    return list;
  }
  function issueUrl(v, i) { return "issue.html?v=" + v.volume + "&i=" + i.issue; }
  function articleUrl(a) { return "article.html?id=" + encodeURIComponent(a.id); }
  function issueLabel(v, i) { return "Vol. " + roman(v.volume) + ", Issue " + i.issue; }
  function absUrl(rel) {
    var base = SITE.siteUrl ? SITE.siteUrl.replace(/\/?$/, "/") : location.href.replace(/[^\/]*$/, "");
    return base + rel;
  }

  /* ---------- icons ---------- */
  var ICONS = {
    facebook: '<path d="M14 8h3V4h-3c-2.8 0-4.5 1.8-4.5 4.6V11H7v4h2.5v9h4v-9h3l.5-4h-3.5V8.8c0-.5.3-.8.5-.8z"/>',
    instagram: '<rect x="3" y="3" width="18" height="18" rx="5" fill="none" stroke="currentColor" stroke-width="2"/><circle cx="12" cy="12" r="4" fill="none" stroke="currentColor" stroke-width="2"/><circle cx="17.5" cy="6.5" r="1.3"/>',
    tiktok: '<path d="M16 3c.3 2.4 1.8 4 4 4.2v3.4c-1.5 0-2.8-.4-4-1.2v6.3A5.8 5.8 0 1 1 10.2 10v3.5a2.4 2.4 0 1 0 2.4 2.4V3H16z"/>',
    x: '<path d="M4 3h4.5l4 5.6L17.3 3H20l-6.3 7.3L21 21h-4.5l-4.4-6.1L6.8 21H4l6.8-7.8z"/>',
    youtube: '<path d="M22 8.2a3 3 0 0 0-2.1-2.1C18 5.6 12 5.6 12 5.6s-6 0-7.9.5A3 3 0 0 0 2 8.2 31 31 0 0 0 1.6 12 31 31 0 0 0 2 15.8a3 3 0 0 0 2.1 2.1c1.9.5 7.9.5 7.9.5s6 0 7.9-.5a3 3 0 0 0 2.1-2.1c.3-1.2.4-2.5.4-3.8s-.1-2.6-.4-3.8zM10 15V9l5.2 3z"/>',
    link: '<path d="M10 14a5 5 0 0 0 7 0l3-3a5 5 0 0 0-7-7l-1 1M14 10a5 5 0 0 0-7 0l-3 3a5 5 0 0 0 7 7l1-1" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"/>',
    mail: '<rect x="3" y="5" width="18" height="14" rx="2" fill="none" stroke="currentColor" stroke-width="2"/><path d="m3 7 9 6 9-6" fill="none" stroke="currentColor" stroke-width="2"/>'
  };
  var NAMES = { facebook: "Facebook", instagram: "Instagram", tiktok: "TikTok", x: "X", youtube: "YouTube" };
  function icon(name) { return '<svg viewBox="0 0 24 24" aria-hidden="true" fill="currentColor">' + ICONS[name] + "</svg>"; }

  function socialLinks(cls) {
    return Object.keys(NAMES).filter(function (k) { return SITE.social[k]; }).map(function (k) {
      return '<a class="' + cls + '" href="' + esc(SITE.social[k]) + '" target="_blank" rel="noopener" aria-label="' + NAMES[k] + '">' + icon(k) + "</a>";
    }).join("");
  }

  /* ---------- header & footer ---------- */
  function renderChrome() {
    var page = document.body.dataset.page;
    var nav = [["index.html", "Home", "home"], ["issues.html", "Issues", "issues"], ["about.html", "About", "about"], ["contact.html", "Contact", "contact"]];
    var latest = allIssues()[0];
    var today = new Date().toLocaleDateString("en-PH", { weekday: "long", year: "numeric", month: "long", day: "numeric" });

    var header = $("#site-header");
    if (header) header.innerHTML =
      '<div class="topbar"><div class="wrap topbar-inner">' +
        "<span>" + esc(today) + "</span>" +
        '<span class="topbar-social">' + socialLinks("ico") + "</span>" +
      "</div></div>" +
      '<div class="wrap masthead">' +
        '<p class="masthead-kicker">' + esc(SITE.school) + " &middot; " + esc(SITE.department) + "</p>" +
        '<a href="index.html" class="masthead-title">' + esc(SITE.name) + "</a>" +
        '<p class="masthead-tag">' + esc(SITE.tagline) + "</p>" +
        (latest ? '<p class="masthead-edition">' + esc(issueLabel(latest.vol, latest.iss)) + " &middot; A.Y. " + esc(latest.vol.ay) + "</p>" : "") +
      "</div>" +
      '<nav class="mainnav" aria-label="Main"><div class="wrap mainnav-inner">' +
        '<button class="navtoggle" aria-expanded="false" aria-controls="navlist">Menu</button>' +
        '<ul id="navlist">' + nav.map(function (n) {
          return '<li><a href="' + n[0] + '"' + (page === n[2] ? ' aria-current="page"' : "") + ">" + n[1] + "</a></li>";
        }).join("") + "</ul>" +
      "</div></nav>";

    var t = $(".navtoggle");
    if (t) t.addEventListener("click", function () {
      var open = document.body.classList.toggle("nav-open");
      t.setAttribute("aria-expanded", open);
    });

    var footer = $("#site-footer");
    if (footer) footer.innerHTML =
      '<div class="wrap footer-inner">' +
        '<div><p class="footer-title">' + esc(SITE.name) + "</p>" +
          "<p>" + esc(SITE.tagline) + "<br>" + esc(SITE.school) + "</p></div>" +
        "<div><p class=\"footer-head\">Read</p><ul>" +
          '<li><a href="issues.html">All issues</a></li>' +
          (latest ? '<li><a href="' + issueUrl(latest.vol, latest.iss) + '">Latest issue</a></li>' : "") +
          '<li><a href="about.html">The staff</a></li></ul></div>' +
        '<div><p class="footer-head">Follow us</p><div class="footer-social">' + socialLinks("ico ico-lg") + "</div>" +
          '<p><a href="mailto:' + esc(SITE.email) + '">' + esc(SITE.email) + "</a></p></div>" +
      "</div>" +
      '<div class="wrap footer-base">&copy; ' + new Date().getFullYear() + " " + esc(SITE.name) + ". All rights reserved. " + (SITE.motto ? "<em>" + esc(SITE.motto) + "</em>" : "") + "</div>";
  }

  /* ---------- pieces ---------- */
  function cover(v, i, size) {
    if (i.cover) return '<img class="cover-img" src="' + esc(i.cover) + '" alt="Cover of ' + esc(SITE.name) + " " + esc(issueLabel(v, i)) + '">';
    return '<div class="cover cover-' + (size || "md") + '" aria-hidden="true">' +
      '<span class="cover-name">' + esc(SITE.name) + "</span>" +
      '<span class="cover-rule"></span>' +
      '<span class="cover-theme">' + esc(i.theme || i.term) + "</span>" +
      '<span class="cover-meta">Vol. ' + roman(v.volume) + " &middot; No. " + i.issue + "<br>A.Y. " + esc(v.ay) + "</span>" +
    "</div>";
  }

  function articleCard(x, opts) {
    opts = opts || {};
    return '<article class="card">' +
      '<a class="tag tag-' + slugSection(x.art.section) + '" href="issue.html?v=' + x.vol.volume + "&i=" + x.iss.issue + "#" + slugSection(x.art.section) + '">' + esc(x.art.section) + "</a>" +
      '<h3><a href="' + articleUrl(x.art) + '">' + esc(x.art.title) + "</a></h3>" +
      (opts.noExcerpt ? "" : "<p>" + esc(x.art.excerpt) + "</p>") +
      '<p class="byline">By ' + esc(x.art.author) + (opts.showIssue ? " &middot; " + esc(issueLabel(x.vol, x.iss)) : "") + "</p>" +
    "</article>";
  }

  function issueCard(v, i) {
    return '<a class="issue-card" href="' + issueUrl(v, i) + '">' +
      cover(v, i, "sm") +
      '<span class="issue-card-body">' +
        '<span class="issue-card-label">Issue ' + i.issue + " &middot; " + esc(i.term) + "</span>" +
        '<span class="issue-card-title">' + esc(i.theme || issueLabel(v, i)) + "</span>" +
        '<span class="issue-card-date">' + esc(i.date) + " &middot; " + i.articles.length + " stor" + (i.articles.length === 1 ? "y" : "ies") + "</span>" +
      "</span></a>";
  }

  function shareBar(title, rel) {
    var url = absUrl(rel), u = encodeURIComponent(url), t = encodeURIComponent(title);
    return '<div class="share" aria-label="Share">' +
      '<span class="share-label">Share</span>' +
      '<a class="ico" href="https://www.facebook.com/sharer/sharer.php?u=' + u + '" target="_blank" rel="noopener" aria-label="Share on Facebook">' + icon("facebook") + "</a>" +
      '<a class="ico" href="https://twitter.com/intent/tweet?url=' + u + "&text=" + t + '" target="_blank" rel="noopener" aria-label="Share on X">' + icon("x") + "</a>" +
      '<a class="ico" href="mailto:?subject=' + t + "&body=" + u + '" aria-label="Share by email">' + icon("mail") + "</a>" +
      '<button class="ico copylink" data-url="' + esc(url) + '" aria-label="Copy link">' + icon("link") + "</button>" +
      '<span class="copied" role="status"></span>' +
    "</div>";
  }
  function wireShare() {
    document.querySelectorAll(".copylink").forEach(function (b) {
      b.addEventListener("click", function () {
        var done = function () { var s = b.parentNode.querySelector(".copied"); s.textContent = "Link copied"; setTimeout(function () { s.textContent = ""; }, 2000); };
        if (navigator.share && /Mobi/.test(navigator.userAgent)) { navigator.share({ url: b.dataset.url, title: document.title }).catch(function () {}); return; }
        if (navigator.clipboard) navigator.clipboard.writeText(b.dataset.url).then(done);
        else { prompt("Copy this link:", b.dataset.url); }
      });
    });
  }

  function followBox() {
    if (!socialLinks("x").length) return "";
    return '<aside class="follow"><h2>Follow The Angelicum</h2><p>Get new stories, issue releases, and campus updates on our pages.</p>' +
      '<div class="follow-links">' + Object.keys(NAMES).filter(function (k) { return SITE.social[k]; }).map(function (k) {
        return '<a class="follow-btn follow-' + k + '" href="' + esc(SITE.social[k]) + '" target="_blank" rel="noopener">' + icon(k) + "<span>" + NAMES[k] + "</span></a>";
      }).join("") + "</div></aside>";
  }

  /* ---------- pages ---------- */
  var pages = {
    home: function () {
      var issues = allIssues(), main = $("#main");
      if (!issues.length) { main.innerHTML = '<div class="wrap"><p>No issues yet.</p></div>'; return; }
      var L = issues[0], arts = L.iss.articles.map(function (a) { return { vol: L.vol, iss: L.iss, art: a }; });
      var lead = arts.filter(function (x) { return x.art.featured; })[0] || arts[0];
      var rest = arts.filter(function (x) { return x !== lead; });

      main.innerHTML =
        '<section class="wrap hero">' +
          '<div class="hero-lead">' +
            '<p class="eyebrow">Latest &middot; ' + esc(issueLabel(L.vol, L.iss)) + "</p>" +
            '<a class="tag tag-' + slugSection(lead.art.section) + '">' + esc(lead.art.section) + "</a>" +
            '<h1><a href="' + articleUrl(lead.art) + '">' + esc(lead.art.title) + "</a></h1>" +
            '<p class="lede">' + esc(lead.art.excerpt) + "</p>" +
            '<p class="byline">By ' + esc(lead.art.author) + " &middot; " + esc(lead.art.date) + "</p>" +
            '<a class="btn" href="' + articleUrl(lead.art) + '">Read the story</a>' +
          "</div>" +
          '<div class="hero-issue">' +
            '<a href="' + issueUrl(L.vol, L.iss) + '">' + cover(L.vol, L.iss, "lg") + "</a>" +
            '<p class="hero-issue-cap"><strong>' + esc(L.iss.theme || "") + "</strong><br>" + esc(L.iss.term) + " &middot; " + esc(L.iss.date) + "</p>" +
            '<div class="btnrow"><a class="btn btn-outline" href="' + issueUrl(L.vol, L.iss) + '">Open this issue</a>' +
            (L.iss.pdf ? '<a class="btn btn-outline" href="' + esc(L.iss.pdf) + '" target="_blank" rel="noopener">Print edition</a>' : "") + "</div>" +
          "</div>" +
        "</section>" +
        '<section class="wrap"><h2 class="rule-head"><span>In this issue</span></h2>' +
          '<div class="grid grid-3">' + rest.map(function (x) { return articleCard(x); }).join("") + "</div></section>" +
        '<section class="wrap">' + followBox() + "</section>" +
        '<section class="wrap"><h2 class="rule-head"><span>Recent issues</span></h2>' +
          '<div class="issue-row">' + issues.slice(0, 4).map(function (x) { return issueCard(x.vol, x.iss); }).join("") + "</div>" +
          '<p class="more"><a href="issues.html">See every volume &rarr;</a></p></section>';
    },

    issues: function () {
      $("#main").innerHTML =
        '<section class="wrap page-head"><p class="eyebrow">Archive</p><h1>All Issues</h1>' +
          "<p>The Angelicum publishes one volume each academic year, with two issues per volume.</p></section>" +
        VOLUMES.slice().sort(function (a, b) { return b.volume - a.volume; }).map(function (v) {
          var slots = [1, 2].map(function (n) {
            var i = v.issues.filter(function (x) { return x.issue === n; })[0];
            return i ? issueCard(v, i) :
              '<div class="issue-card issue-card-soon"><span class="cover cover-sm cover-empty">Issue ' + n + '</span><span class="issue-card-body"><span class="issue-card-label">Issue ' + n + '</span><span class="issue-card-title">Coming soon</span></span></div>';
          });
          v.issues.filter(function (x) { return x.issue > 2; }).forEach(function (i) { slots.push(issueCard(v, i)); });
          return '<section class="wrap volume"><h2 class="rule-head"><span>Volume ' + roman(v.volume) + "</span><small>A.Y. " + esc(v.ay) + "</small></h2>" +
            '<div class="issue-row issue-row-2">' + slots.join("") + "</div></section>";
        }).join("");
    },

    issue: function () {
      var v = VOLUMES.filter(function (x) { return String(x.volume) === param("v"); })[0];
      var i = v && v.issues.filter(function (x) { return String(x.issue) === param("i"); })[0];
      if (!i) return notFound("That issue could not be found.");
      document.title = issueLabel(v, i) + " — " + SITE.name;
      var bySection = {};
      i.articles.forEach(function (a) { (bySection[a.section] = bySection[a.section] || []).push(a); });
      var order = (window.SECTIONS || []).concat(Object.keys(bySection)).filter(function (s, idx, arr) { return bySection[s] && arr.indexOf(s) === idx; });

      $("#main").innerHTML =
        '<section class="wrap issue-head">' +
          '<div class="issue-head-cover">' + cover(v, i, "lg") + "</div>" +
          '<div><p class="eyebrow">Volume ' + roman(v.volume) + " &middot; A.Y. " + esc(v.ay) + "</p>" +
            "<h1>Issue " + i.issue + (i.theme ? ": " + esc(i.theme) : "") + "</h1>" +
            '<p class="meta">' + esc(i.term) + " &middot; " + esc(i.date) + "</p>" +
            "<p>" + esc(i.summary) + "</p>" +
            (order.length > 1 ? '<p class="toc">' + order.map(function (s) { return '<a href="#' + slugSection(s) + '">' + esc(s) + "</a>"; }).join("") + "</p>" : "") +
            '<div class="btnrow">' + (i.pdf ? '<a class="btn" href="' + esc(i.pdf) + '" target="_blank" rel="noopener">Read the print edition</a>' : "") + "</div>" +
            shareBar(SITE.name + " — " + issueLabel(v, i), issueUrl(v, i)) +
          "</div></section>" +
        order.map(function (s) {
          return '<section class="wrap" id="' + slugSection(s) + '"><h2 class="rule-head"><span>' + esc(s) + "</span></h2>" +
            '<div class="grid grid-3">' + bySection[s].map(function (a) { return articleCard({ vol: v, iss: i, art: a }); }).join("") + "</div></section>";
        }).join("") +
        '<section class="wrap"><p class="more"><a href="issues.html">&larr; All issues</a></p></section>';
      wireShare();
    },

    article: function () {
      var all = allArticles(), id = param("id");
      var x = all.filter(function (y) { return y.art.id === id; })[0];
      if (!x) return notFound("That article could not be found.");
      var a = x.art;
      document.title = a.title + " — " + SITE.name;
      var md = document.querySelector('meta[name="description"]'); if (md) md.content = a.excerpt;

      var body = (a.body || []).map(function (p) {
        if (p.indexOf("## ") === 0) return "<h2>" + esc(p.slice(3)) + "</h2>";
        if (p.indexOf("> ") === 0) return "<blockquote>" + esc(p.slice(2)) + "</blockquote>";
        return "<p>" + esc(p) + "</p>";
      }).join("");
      var related = x.iss.articles.filter(function (o) { return o.id !== a.id; }).slice(0, 3)
        .map(function (o) { return articleCard({ vol: x.vol, iss: x.iss, art: o }, { noExcerpt: true }); }).join("");

      $("#main").innerHTML =
        '<article class="wrap story' + (a.section === "Literary" ? " story-literary" : "") + '">' +
          '<p class="crumbs"><a href="' + issueUrl(x.vol, x.iss) + '">' + esc(issueLabel(x.vol, x.iss)) + "</a> / " + esc(a.section) + "</p>" +
          "<h1>" + esc(a.title) + "</h1>" +
          '<p class="lede">' + esc(a.excerpt) + "</p>" +
          '<div class="story-meta"><p class="byline">By <strong>' + esc(a.author) + "</strong> &middot; " + esc(a.date) + "</p>" + shareBar(a.title, articleUrl(a)) + "</div>" +
          (a.image ? '<figure><img src="' + esc(a.image) + '" alt="' + esc(a.imageCaption || "") + '">' + (a.imageCaption ? "<figcaption>" + esc(a.imageCaption) + "</figcaption>" : "") + "</figure>" : "") +
          '<div class="story-body">' + body + "</div>" +
          (a.section === "Opinion" || a.section === "Editorial" ? '<p class="note">' + (a.section === "Opinion" ? "Views expressed in this column are the writer's own." : "This editorial represents the position of the Editorial Board.") + "</p>" : "") +
        "</article>" +
        '<section class="wrap">' + followBox() + "</section>" +
        (related ? '<section class="wrap"><h2 class="rule-head"><span>More from this issue</span></h2><div class="grid grid-3">' + related + "</div></section>" : "");
      wireShare();
    },

    about: function () {
      function list(arr) { return arr.map(function (p) { return '<li><span class="role">' + esc(p.role) + '</span><span class="name">' + esc(p.name) + "</span></li>"; }).join(""); }
      $("#main").innerHTML =
        '<section class="wrap page-head"><p class="eyebrow">About</p><h1>' + esc(SITE.name) + "</h1>" +
          "<p>" + esc(SITE.tagline) + " of " + esc(SITE.school) + ".</p></section>" +
        '<section class="wrap about-grid"><div class="prose">' +
          "<h2>Who we are</h2>" +
          "<p>" + esc(SITE.name) + " is the student publication of the " + esc(SITE.department) + " of " + esc(SITE.school) + ". We report on campus news, give space to student opinion, and publish the features, literary works, and art of our community.</p>" +
          "<h2>How we publish</h2>" +
          "<p>Every academic year is one <strong>volume</strong>. Each volume has <strong>two issues</strong>, usually one per semester. Every story from each issue is here, and you can read the print edition of each issue where one is posted.</p>" +
          "<h2>Write for us</h2>" +
          '<p>Have a story idea, a letter to the editor, or a literary piece? Visit our <a href="contact.html">contact page</a>.</p>' +
        "</div>" +
        '<div class="masthead-box"><h2>Editorial Board</h2><p class="meta">A.Y. ' + esc(STAFF.ay) + "</p>" +
          "<ul>" + list(STAFF.editorialBoard) + "</ul><h3>Staff</h3><ul>" + list(STAFF.staff) + "</ul>" +
          "<ul class=\"adviser\">" + list([STAFF.adviser]) + "</ul></div></section>";
    },

    "404": function () { notFound("The page you were looking for isn't here."); },

    contact: function () {
      $("#main").innerHTML =
        '<section class="wrap page-head"><p class="eyebrow">Contact</p><h1>Get in touch</h1>' +
          "<p>Story tips, corrections, letters to the editor, and contributions are welcome.</p></section>" +
        '<section class="wrap contact-grid">' +
          '<div class="contact-card"><h2>Email</h2><p><a href="mailto:' + esc(SITE.email) + '">' + esc(SITE.email) + "</a></p>" +
            "<h2>Office</h2><p>" + esc(SITE.location) + "</p>" +
            "<h2>Submissions</h2><p>Send articles, poems, photos, or artwork by email with your full name, program, and year level. Submissions may be edited for length and clarity.</p>" +
            "<h2>Corrections</h2><p>If we got something wrong, tell us. We correct errors and say so.</p></div>" +
          followBox() +
        "</section>";
    }
  };

  function notFound(msg) {
    $("#main").innerHTML = '<section class="wrap page-head"><h1>Not found</h1><p>' + esc(msg) + '</p><p><a class="btn" href="index.html">Back to the front page</a></p></section>';
  }

  renderChrome();
  var fn = pages[document.body.dataset.page];
  if (fn) fn();
})();
