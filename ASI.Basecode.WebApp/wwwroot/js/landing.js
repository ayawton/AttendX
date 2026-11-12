(function () {
    "use strict";

    var reduceMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    var reveals = document.querySelectorAll("[data-reveal]");
    var canObserve = "IntersectionObserver" in window && !reduceMotion;

    if (!reveals.length) {
        return;
    }

    Array.prototype.forEach.call(reveals, function (element) {
        var delay = element.getAttribute("data-reveal-delay");
        if (delay) {
            element.style.setProperty("--reveal-delay", delay + "ms");
        }
    });

    if (!canObserve) {
        Array.prototype.forEach.call(reveals, function (element) {
            element.classList.add("is-visible");
        });
    } else {
        document.documentElement.classList.add("lp-reveal-ready");
        var revealObserver = new IntersectionObserver(function (entries) {
            entries.forEach(function (entry) {
                if (!entry.isIntersecting) {
                    return;
                }
                entry.target.classList.add("is-visible");
                revealObserver.unobserve(entry.target);
            });
        }, { rootMargin: "0px 0px -8% 0px", threshold: 0.12 });

        Array.prototype.forEach.call(reveals, function (element) {
            revealObserver.observe(element);
        });
    }

    // Floating nav becomes more solid after the top of the page scrolls away.
    var nav = document.querySelector(".lp-nav");
    if (nav && "IntersectionObserver" in window) {
        var sentinel = document.createElement("div");
        sentinel.className = "lp-scroll-sentinel";
        sentinel.setAttribute("aria-hidden", "true");
        document.body.insertBefore(sentinel, document.body.firstChild);

        var navObserver = new IntersectionObserver(function (entries) {
            nav.classList.toggle("is-scrolled", !entries[0].isIntersecting);
        }, { threshold: 0 });
        navObserver.observe(sentinel);
    }

    // Mobile navigation.
    var toggle = document.querySelector(".lp-nav-toggle");
    var menu = document.getElementById("landing-menu");
    if (!toggle || !menu) {
        return;
    }

    function closeMenu() {
        menu.classList.remove("is-open");
        toggle.setAttribute("aria-expanded", "false");
        toggle.setAttribute("aria-label", "Open menu");
    }

    toggle.addEventListener("click", function () {
        var open = menu.classList.toggle("is-open");
        toggle.setAttribute("aria-expanded", open ? "true" : "false");
        toggle.setAttribute("aria-label", open ? "Close menu" : "Open menu");
    });

    Array.prototype.forEach.call(menu.querySelectorAll("a"), function (link) {
        link.addEventListener("click", closeMenu);
    });

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape") {
            closeMenu();
        }
    });

    var resizeTimer;
    window.addEventListener("resize", function () {
        window.clearTimeout(resizeTimer);
        resizeTimer = window.setTimeout(function () {
            if (window.innerWidth > 900) {
                closeMenu();
            }
        }, 120);
    });
})();
