import { forwardRef, type MouseEvent } from 'react';
import { flushSync } from 'react-dom';
import { Link, useNavigate, type LinkProps, type To } from 'react-router-dom';
import { prefersLessMotion } from './a11yPrefs';

/**
 * Corre un cambio de pantalla dentro de una View Transition si el navegador la soporta
 * y la persona no pidió movimiento reducido (en el sistema o en el modo accesible). Si no, el cambio ocurre igual, sin animación.
 */
export function withViewTransition(update: () => void) {
  if (typeof document.startViewTransition !== 'function' || prefersLessMotion()) {
    update();
    return;
  }
  document.startViewTransition(() => flushSync(update));
}

export function useTransitionNavigate() {
  const navigate = useNavigate();
  return (to: To, options?: { state?: unknown; replace?: boolean }) => withViewTransition(() => navigate(to, options));
}

function isPlainClick(e: MouseEvent) {
  return e.button === 0 && !e.metaKey && !e.ctrlKey && !e.shiftKey && !e.altKey;
}

/**
 * Link con transición. `onBeforeTransition` permite marcar elementos con view-transition-name
 * justo antes de la captura (por ejemplo, el dibujo del item que se va a "mover" al detalle).
 */
export const TransitionLink = forwardRef<
  HTMLAnchorElement,
  LinkProps & { onBeforeTransition?: (e: MouseEvent<HTMLAnchorElement>) => void }
>(function TransitionLink({ onBeforeTransition, onClick, to, state, replace, ...rest }, ref) {
  const navigate = useNavigate();
  return (
    <Link
      ref={ref}
      to={to}
      state={state}
      replace={replace}
      {...rest}
      onClick={(e) => {
        onClick?.(e);
        if (e.defaultPrevented || !isPlainClick(e) || rest.target) return;
        e.preventDefault();
        onBeforeTransition?.(e);
        withViewTransition(() => navigate(to, { state, replace }));
      }}
    />
  );
});
