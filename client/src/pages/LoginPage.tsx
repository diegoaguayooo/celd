import { useState, type FormEvent } from 'react';
import { useLocation } from 'react-router-dom';
import { describeError } from '../api/apiClient';
import { useAuth } from '../auth/AuthContext';
import { Feedback } from '../components/AsyncState';
import { useTransitionNavigate } from '../transitions';

type LocationState = { from?: string; reserve?: string } | null;

/** FR-AUT-001: el mensaje de error no dice si falló el usuario o la contraseña (lo decide el servidor). */
export function LoginPage() {
  const { login } = useAuth();
  const go = useTransitionNavigate();
  const state = useLocation().state as LocationState;
  const [userName, setUserName] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const me = await login(userName, password);
      // Menos clics: se vuelve a donde estaba la persona; Staff aterriza directo en su cola.
      const from = state?.from && state.from !== '/login' ? state.from : null;
      if (me.role === 'Staff') {
        go(from && from !== '/' ? from : '/staff', { replace: true });
      } else {
        go(from ?? '/', { replace: true, state: state?.reserve ? { autoReserve: state.reserve } : null });
      }
    } catch (err) {
      setError(describeError(err));
      setBusy(false);
    }
  }

  return (
    <section aria-labelledby="login-title" className="login">
      <div className="login-card glass">
        <span className="wordmark-mark wordmark-mark-large" aria-hidden="true" />
        <h1 id="login-title" className="login-title">
          Iniciar sesión
        </h1>
        <p className="login-lede">
          {state?.reserve ? 'Entra y terminamos tu reserva al instante.' : 'Usa la cuenta que te dio el lending desk.'}
        </p>
        <form onSubmit={onSubmit} className="stack">
          <label className="field">
            <span className="field-label">Usuario</span>
            <input value={userName} onChange={(e) => setUserName(e.target.value)} autoComplete="username" autoFocus required />
          </label>
          <label className="field">
            <span className="field-label">Contraseña</span>
            <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="current-password" required />
          </label>
          <button type="submit" className="btn btn-primary btn-large" disabled={busy}>
            {busy ? 'Entrando…' : 'Entrar'}
          </button>
        </form>
        {error && <Feedback kind="error" text={error} />}
      </div>
    </section>
  );
}
