import { Component, type ReactNode } from 'react';

/**
 * Si una pantalla falla al dibujarse, se muestra un aviso con salida en vez de una página en blanco.
 * Se reinicia al cambiar de ruta (ver `resetKey` en App). No afecta datos: el servidor no cambió nada.
 */
export class ErrorBoundary extends Component<{ resetKey: string; children: ReactNode }, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  componentDidCatch(error: unknown) {
    console.error('Fallo al dibujar la pantalla', error);
  }

  componentDidUpdate(prev: { resetKey: string }) {
    if (prev.resetKey !== this.props.resetKey && this.state.failed) this.setState({ failed: false });
  }

  render() {
    if (!this.state.failed) return this.props.children;
    return (
      <div role="alert" className="state-panel">
        <p>Esta pantalla no se pudo mostrar. Tus reservas no cambiaron.</p>
        <div className="state-actions">
          <button type="button" className="btn btn-primary" onClick={() => this.setState({ failed: false })}>
            Reintentar
          </button>
          <a className="btn btn-secondary" href="/">
            Ir al catálogo
          </a>
        </div>
      </div>
    );
  }
}
