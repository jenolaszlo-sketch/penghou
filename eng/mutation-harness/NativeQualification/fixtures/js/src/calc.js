// Native mutation qualification fixture — JavaScript side.
//
// Contracts carry independently specified truth tables written from the
// contract statement. The deliberately untested function guarantees real
// survivors so the native population is not manufactured.

export function add(a, b) {
  return a + b;
}

export function subtract(a, b) {
  return a - b;
}

export function isAdult(age) {
  return age >= 18;
}

export function clamp(value, low, high) {
  if (value < low) return low;
  if (value > high) return high;
  return value;
}

// JS-NQ-07: deliberately NOT covered by the test suite — its mutants survive.
export function formatList(items) {
  return items.join(",");
}