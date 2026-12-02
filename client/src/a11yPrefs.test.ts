import { describe, expect, it } from 'vitest';
import { FULL, OFF, isFullMode, parsePrefs, prefsToAttributes, systemDefaults } from './a11yPrefs';

describe('preferencias del modo accesible', () => {
  it('sin nada guardado usa los valores por defecto', () => {
    expect(parsePrefs(null, OFF)).toEqual(OFF);
  });

  it('JSON roto o con tipos equivocados cae al valor por defecto de cada campo', () => {
    expect(parsePrefs('{no es json', OFF)).toEqual(OFF);
    expect(parsePrefs('"texto"', OFF)).toEqual(OFF);
    expect(parsePrefs(JSON.stringify({ contrast: 'sí', text: 'gigante', motion: true }), OFF)).toEqual({ ...OFF, motion: true });
  });

  it('lee lo que se guardó', () => {
    expect(parsePrefs(JSON.stringify(FULL), OFF)).toEqual(FULL);
    expect(parsePrefs(JSON.stringify({ ...OFF, text: 'xlarge' }), OFF).text).toBe('xlarge');
  });

  it('respeta lo que el sistema ya pide (más contraste, menos movimiento)', () => {
    const d = systemDefaults((q) => q === '(prefers-contrast: more)');
    expect(d).toEqual({ ...OFF, contrast: true });
  });

  it('el modo completo exige todos los ajustes y texto mayor al normal', () => {
    expect(isFullMode(FULL)).toBe(true);
    expect(isFullMode({ ...FULL, text: 'xlarge' })).toBe(true);
    expect(isFullMode({ ...FULL, text: 'normal' })).toBe(false);
    expect(isFullMode({ ...FULL, targets: false })).toBe(false);
    expect(isFullMode(OFF)).toBe(false);
  });

  it('cada ajuste activo se vuelve un atributo y los inactivos se quitan', () => {
    expect(prefsToAttributes(FULL)).toEqual({
      'data-a11y-contrast': '',
      'data-a11y-motion': '',
      'data-a11y-text': 'large',
      'data-a11y-spacing': '',
      'data-a11y-targets': '',
    });
    expect(Object.values(prefsToAttributes(OFF)).every((v) => v === null)).toBe(true);
  });
});
