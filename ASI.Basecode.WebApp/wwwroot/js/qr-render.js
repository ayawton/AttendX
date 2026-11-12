/* AttendX: renders every element with a data-qr attribute as a QR code.
   Requires the qrcode.js library loaded before this file. */
(function () {
    'use strict';

    var holders = document.querySelectorAll('[data-qr]');
    if (!holders.length || typeof qrcode !== 'function') { return; }

    Array.prototype.forEach.call(holders, function (holder) {
        var value = holder.getAttribute('data-qr');
        if (!value) { return; }

        var qr = qrcode(0, 'M');
        qr.addData(value);
        qr.make();
        holder.innerHTML = qr.createSvgTag({ cellSize: 6, margin: 2, scalable: true });
    });
})();
