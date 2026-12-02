import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { FULL, OFF, applyPrefs, isFullMode, loadPrefs, savePrefs, type A11yPrefs, type TextSize } from '../a11yPrefs';

function Switch({
  checked,
  onChange,
  label,
  hint,
  strong,
}: {
  checked: boolean;
  onChange: (v: boolean) => void;
  label: string;
  hint: string;
  strong?: boolean;
}) {
  const hintId = useId();
  return (
    <label className={`switch a11y-option${strong ? ' a11y-option-main' : ''}`}>
      <input type="checkbox" role="switch" checked={checked} aria-describedby={hintId} onChange={(e) => onChange(e.target.checked)} />
      <span className="switch-track" aria-hidden="true" />
      <span className="a11y-option-text">
        <span className="a11y-option-label">{label}</span>
        <span id={hintId} className="a11y-option-hint">
          {hint}
        </span>
      </span>
    </label>
  );
}

const SIZES: { value: TextSize; label: string }[] = [
  { value: 'normal', label: 'Normal' },
  { value: 'large', label: 'Grande' },
  { value: 'xlarge', label: 'Muy grande' },
];

function Icon(): ReactNode {
  // Figura universal de accesibilidad (decorativa: el botón lleva su nombre en texto).
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <circle cx="12" cy="12" r="10" />
      <circle cx="12" cy="7.2" r="1.4" className="a11y-icon-fill" />
      <path d="M7 9.8l5 1.1 5-1.1M12 10.9v3.4M9.6 18.2l2.4-3.9 2.4 3.9" />
    </svg>
  );
}

/**
 * Botón de la esquina superior derecha que abre los ajustes de accesibilidad.
 * Patrón "disclosure": el panel no es modal, se cierra con Escape (el foco vuelve al botón)
 * o al hacer clic fuera, y cada cambio se anuncia en una región role="status".
 */
export function AccessibilityMenu() {
  const [prefs, setPrefs] = useState<A11yPrefs>(loadPrefs);
  const [open, setOpen] = useState(false);
  const [announcement, setAnnouncement] = useState('');
  const buttonRef = useRef<HTMLButtonElement>(null);
  const panelRef = useRef<HTMLDivElement>(null);
  const panelId = useId();
  const titleId = useId();
  const full = isFullMode(prefs);

  // Solo se guarda lo que la persona cambia: si nunca tocó nada, se sigue lo que pida el sistema.
  useEffect(() => applyPrefs(prefs), [prefs]);

  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        setOpen(false);
        buttonRef.current?.focus();
      }
    };
    const onPointer = (e: PointerEvent) => {
      const t = e.target as Node;
      if (!panelRef.current?.contains(t) && !buttonRef.current?.contains(t)) setOpen(false);
    };
    document.addEventListener('keydown', onKey);
    document.addEventListener('pointerdown', onPointer);
    return () => {
      document.removeEventListener('keydown', onKey);
      document.removeEventListener('pointerdown', onPointer);
    };
  }, [open]);

  const update = (next: A11yPrefs, message: string) => {
    setPrefs(next);
    savePrefs(next);
    setAnnouncement(message);
  };
  const toggle = (key: 'contrast' | 'motion' | 'spacing' | 'targets', label: string) => (v: boolean) =>
    update({ ...prefs, [key]: v }, `${label}: ${v ? 'activado' : 'desactivado'}.`);

  return (
    <div className="a11y">
      <button
        ref={buttonRef}
        type="button"
        className={`btn btn-quiet a11y-toggle${full ? ' is-on' : ''}`}
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => setOpen((o) => !o)}
      >
        <Icon />
        <span className="a11y-toggle-text">Accesibilidad</span>
        {full && <span className="visually-hidden"> (modo accesible activado)</span>}
      </button>

      <div ref={panelRef} id={panelId} className="a11y-panel" role="region" aria-labelledby={titleId} hidden={!open}>
        <h2 id={titleId} className="a11y-title">
          Accesibilidad
        </h2>
        <p className="a11y-intro">Se guarda en este navegador y aplica en todas las pantallas.</p>

        <Switch
          strong
          checked={full}
          onChange={(v) =>
            update(v ? FULL : OFF, v ? 'Modo accesible activado: todos los ajustes están activos.' : 'Modo accesible desactivado.')
          }
          label="Modo accesible"
          hint="Activa todos los ajustes de abajo a la vez."
        />

        <fieldset className="a11y-group">
          <legend className="a11y-legend">Ajustes</legend>
          <Switch
            checked={prefs.contrast}
            onChange={toggle('contrast', 'Alto contraste')}
            label="Alto contraste"
            hint="Texto con contraste 7:1, bordes visibles y fondos sólidos sin transparencias."
          />

          <div className="a11y-size" role="radiogroup" aria-labelledby={`${titleId}-size`}>
            <span id={`${titleId}-size`} className="a11y-option-label">
              Tamaño del texto
            </span>
            <div className="a11y-size-options">
              {SIZES.map((s) => (
                <label key={s.value} className="a11y-size-option">
                  <input
                    type="radio"
                    name={`${titleId}-size`}
                    value={s.value}
                    checked={prefs.text === s.value}
                    onChange={() => update({ ...prefs, text: s.value }, `Tamaño del texto: ${s.label}.`)}
                  />
                  <span>{s.label}</span>
                </label>
              ))}
            </div>
          </div>

          <Switch
            checked={prefs.motion}
            onChange={toggle('motion', 'Sin animaciones')}
            label="Sin animaciones"
            hint="Quita movimientos, transiciones entre pantallas y el fondo animado."
          />
          <Switch
            checked={prefs.spacing}
            onChange={toggle('spacing', 'Lectura fácil')}
            label="Lectura fácil"
            hint="Fuente Atkinson Hyperlegible, más espacio entre líneas y letras, y nombres completos sin recortar."
          />
          <Switch
            checked={prefs.targets}
            onChange={toggle('targets', 'Enlaces y botones visibles')}
            label="Enlaces y botones visibles"
            hint="Enlaces subrayados, foco más grueso y botones de al menos 44 × 44 píxeles."
          />
        </fieldset>

        <button
          type="button"
          className="btn btn-secondary btn-small a11y-reset"
          onClick={() => update(OFF, 'Ajustes de accesibilidad restablecidos.')}
        >
          Restablecer
        </button>
        <p role="status" className="visually-hidden">
          {announcement}
        </p>
      </div>
    </div>
  );
}
