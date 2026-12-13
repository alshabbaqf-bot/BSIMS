// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// Pages restored from the back/forward cache show the data from when they were first opened
// (e.g. before a status change). Reload them so lists and figures are always current.
window.addEventListener("pageshow", function (event) {
    if (event.persisted) window.location.reload();
});