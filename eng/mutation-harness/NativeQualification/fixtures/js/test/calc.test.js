import { describe, it, expect } from 'vitest';
import { add, subtract, isAdult, clamp } from '../src/calc.js';

// Independent semantic oracles: assertions come from the documented truth
// tables, not from the implementation.
describe('add', () => {
  it('adds positive numbers', () => expect(add(2, 3)).toBe(5));
  it('handles negatives', () => expect(add(-1, 1)).toBe(0));
  it('handles zero', () => expect(add(0, 0)).toBe(0));
});

describe('subtract', () => {
  it('subtracts', () => expect(subtract(10, 4)).toBe(6));
});

describe('isAdult', () => {
  it('true at and above 18', () => {
    expect(isAdult(18)).toBe(true);
    expect(isAdult(25)).toBe(true);
  });
  // Deliberately NO assertion for isAdult(17): the boundary mutant survives.
});

describe('clamp', () => {
  it('clamps low', () => expect(clamp(0, 5, 10)).toBe(5));
  it('passes through', () => expect(clamp(7, 5, 10)).toBe(7));
  it('clamps high', () => expect(clamp(20, 5, 10)).toBe(10));
});

// formatList is deliberately untested — its mutants survive.