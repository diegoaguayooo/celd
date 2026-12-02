/**
 * Preferencias de accesibilidad de la interfaz (modo accesible).
 *
 * Se guardan solo en este navegador (localStorage) y se aplican como atributos data-a11y-* en <html>;
 * styles.css hace el resto. No viajan al servidor: no son datos de la cuenta ni cambian permisos.
 * Si el almacenamiento no está disponible (modo privado, bloqueado), la interfaz funciona igual
 * con los valores por defecto.
 */

export type TextSize = 'normal' | 'large' | 'xlarge';

export interface A11yPrefs {
  /** Contraste AAA (7:1), superficies sólidas y sin escena desenfocada de fondo. */
  contrast: boolean;
  /** Sin animaciones, transiciones ni deriva del fondo. */
  motion: boolean;
  /** Tamaño base del texto: 100 %, 125 % o 150 % del tamaño que la persona configuró en su navegador. */
  text: TextSize;
  /** Fuente Atkinson Hyperlegible, más interlineado y espaciado, y títulos sin recortar. */
  spacing: boolean;
  /** Enlaces subrayados, foco más grueso y controles de al menos 44 × 44 px. */
  targets: boolean;
}

export const STORAGE_KEY = 'celd.a11y';

export const OFF: A11yPrefs = { contrast: false, motion: false, text: 'normal', spacing: false, targets: false };
export const FULL: A11yPrefs = { contrast: true, motion: true, text: 'large', spacing: true, targets: true };

const TEXT_SIZES: readonly TextSize[] = ['normal', 'large', 'xlarge'];

/** El modo accesible está "completo" cuando todos los ajustes están activos (cualquier tamaño mayor al normal). */
export function isFullMode(p: A11yPrefs) {
  return p.contrast && p.motion && p.spacing && p.targets && p.text !== 'normal';
}

/** Valores por defecto: si el sistema ya pide más contraste o menos movimiento, se respeta. */
export function systemDefaults(matches: (query: string) => boolean): A11yPrefs {
  return {
    ...OFF,
    contrast: matches('(prefers-contrast: more)'),
    motion: matches('(prefers-reduced-motion: reduce)'),
  };
}

/** Lee lo guardado. Cualquier valor raro o ausente cae al valor por defecto de ese campo. */
export function parsePrefs(raw: string | null, defaults: A11yPrefs): A11yPrefs {
  if (!raw) return defaults;
  let data: unknown;
  try {
    data = JSON.parse(raw);
  } catch {
    return defaults;
  }
  if (typeof data !== 'object' || data === null) return defaults;
  const d = data as Record<string, unknown>;
  const bool = (k: keyof A11yPrefs) => (typeof d[k] === 'boolean' ? (d[k] as boolean) : (defaults[k] as boolean));
  return {
    contrast: bool('contrast'),
    motion: bool('motion'),
    spacing: bool('spacing'),
    targets: bool('targets'),
    text: TEXT_SIZES.includes(d.text as TextSize) ? (d.text as TextSize) : defaults.text,
  };
}

function mediaMatches(query: string) {
  return typeof window !== 'undefined' && typeof window.matchMedia === 'function' && window.matchMedia(query).matches;
}

export function loadPrefs(): A11yPrefs {
  const defaults = systemDefaults(mediaMatches);
  try {
    return parsePrefs(window.localStorage.getItem(STORAGE_KEY), defaults);
  } catch {
    return defaults;
  }
}

export function savePrefs(p: A11yPrefs) {
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(p));
  } catch {
    // Sin almacenamiento: el ajuste dura hasta recargar la página.
  }
}

/** Atributos que styles.css usa para cada ajuste. Sin el ajuste, el atributo no existe. */
export function prefsToAttributes(p: A11yPrefs): Record<string, string | null> {
  return {
    'data-a11y-contrast': p.contrast ? '' : null,
    'data-a11y-motion': p.motion ? '' : null,
    'data-a11y-text': p.text === 'normal' ? null : p.text,
    'data-a11y-spacing': p.spacing ? '' : null,
    'data-a11y-targets': p.targets ? '' : null,
  };
}

export function applyPrefs(p: A11yPrefs, root: HTMLElement = document.documentElement) {
  for (const [name, value] of Object.entries(prefsToAttributes(p))) {
    if (value === null) root.removeAttribute(name);
    else root.setAttribute(name, value);
  }
  // La barra del navegador en el teléfono sigue el color de fondo del modo.
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', p.contrast ? '#020e19' : '#031627');
}

/** Movimiento reducido por el sistema o por el modo accesible. */
export function prefersLessMotion() {
  return mediaMatches('(prefers-reduced-motion: reduce)') || document.documentElement.hasAttribute('data-a11y-motion');
}
