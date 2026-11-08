import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { describeError } from '../api/apiClient';
import { useAuth } from '../auth/AuthContext';
import { Feedback } from '../components/AsyncState';

/** FR-AUT-001: el mensaje de error no dice si falló el usuario o la contraseña (lo decide el servidor). */
export function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [userName, setUserName] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await login(userName, password);
      navigate('/');
    } catch (err) {
      setError(describeError(err));
    } finally {
      setBusy(false);
    }
  }

  return (
    <section aria-labelledby="login-title">
      <h1 id="login-title">Iniciar sesión</h1>
      <form onSubmit={onSubmit} className="stack">
        <label>
          Usuario
          <input value={userName} onChange={(e) => setUserName(e.target.value)} autoComplete="username" required />
        </label>
        <label>
          Contraseña
          <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="current-password" required />
        </label>
        <button type="submit" disabled={busy}>
          {busy ? 'Entrando…' : 'Entrar'}
        </button>
      </form>
      {error && <Feedback kind="error" text={error} />}
    </section>
  );
}
