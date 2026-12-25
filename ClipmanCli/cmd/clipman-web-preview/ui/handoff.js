"use strict";

function parseHandoff(hash) {
  return hash.startsWith("#")
    && new URLSearchParams(hash.slice(1)).get("handoff") === "return";
}

function copyLabel(baseLabel, enabled) {
  return enabled ? `${baseLabel} and return` : baseLabel;
}

function returnInstruction(enabled, historyLength) {
  if (!enabled) return "";
  return historyLength > 1
    ? "Returning to the previous application."
    : "Copied. Return to the previous application and paste.";
}

const api = { parse: parseHandoff, copyLabel, returnInstruction };
globalThis.ClipmanHandoff = api;
if (typeof module !== "undefined") module.exports = api;
