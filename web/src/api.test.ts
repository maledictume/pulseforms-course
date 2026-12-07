import { describe, expect, it } from 'vitest';
import { newDefinition, newQuestion } from './api';
describe('form constructor defaults', () => {
  it('creates independent questions and options instead of sharing identifiers', () => {
    const first = newQuestion(), second = newQuestion();
    expect(first.id).not.toBe(second.id);
    expect(first.choices[0].id).not.toBe(second.choices[0].id);
  });
  it('starts private and does not set an accidental deadline', () => {
    const form = newDefinition();
    expect(form.listed).toBe(false); expect(form.results).toBe('OwnerOnly'); expect(form.closesAt).toBeNull();
    expect(form.questions).toHaveLength(1);
  });
});
