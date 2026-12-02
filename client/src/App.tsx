import { Navigate, Route, Routes, useLocation, useMatch, useNavigate } from 'react-router-dom';
import { useAuth } from './auth/AuthContext';
import { ReservationPanel } from './components/ReservationPanel';
import { CatalogPage } from './pages/CatalogPage';
import { ItemDetailPage } from './pages/ItemDetailPage';
import { LoginPage } from './pages/LoginPage';
import { AccessibilityMenu } from './components/AccessibilityMenu';
import { Backdrop } from './components/Backdrop';
import { ErrorBoundary } from './components/ErrorBoundary';
import { TransitionLink, withViewTransition } from './transitions';
import { useOnline } from './useOnline';

function RequireRole({ role, children }: { role: 'Student' | 'Staff'; children: JSX.Element }) {
  const { me, loading } = useAuth();
  const location = useLocation();
  if (loading)
    return (
      <p role="status" className="state-note">
        Cargando…
      </p>
    );
  // Solo navegación: el servidor responde 401/403 igual si alguien llama al API directamente.
  if (!me) return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  if (me.role !== role)
    return (
      <div role="alert" className="state-panel">
        <p>Tu rol no tiene acceso a esta página.</p>
      </div>
    );
  return children;
}

/** Enlace de navegación. La píldora activa lleva un view-transition-name y "se desliza" al cambiar. */
function NavItem({ to, end, children }: { to: string; end?: boolean; children: string }) {
  const active = useMatch({ path: to, end: end ?? false }) !== null;
  return (
    <TransitionLink to={to} className="nav-link" aria-current={active ? 'page' : undefined}>
      {active && <span className="nav-indicator" aria-hidden="true" />}
      <span className="nav-text">{children}</span>
    </TransitionLink>
  );
}

function initials(name: string) {
  return name
    .split(/\s+/)
    .map((p) => p[0])
    .join('')
    .slice(0, 2)
    .toUpperCase();
}

export function App() {
  const { me, logout } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const online = useOnline();

  return (
    <>
      <Backdrop />
      <a href="#main" className="skip-link">
        Saltar al contenido
      </a>
      <header className="topbar">
        <div className="topbar-inner">
          <TransitionLink to="/" className="wordmark" aria-label="CELD, ir al catálogo">
            <span className="wordmark-mark" aria-hidden="true" />
            CELD
          </TransitionLink>
          <nav aria-label="Principal" className="topnav">
            <NavItem to="/" end>
              Catálogo
            </NavItem>
            {me?.role === 'Student' && <NavItem to="/my-reservations">Mis reservas</NavItem>}
            {me?.role === 'Staff' && <NavItem to="/staff">Cola de Staff</NavItem>}
          </nav>
          <div className="session">
            {me ? (
              <>
                <span className="who">
                  <span className="avatar" aria-hidden="true">
                    {initials(me.displayName)}
                  </span>
                  <span className="who-text">
                    <span className="who-name">{me.displayName}</span>
                    <span className="who-role">{me.role === 'Staff' ? 'Lending desk' : 'Estudiante'}</span>
                  </span>
                </span>
                <button
                  type="button"
                  className="btn btn-quiet logout"
                  onClick={async () => {
                    await logout();
                    withViewTransition(() => navigate('/'));
                  }}
                >
                  <svg viewBox="0 0 20 20" aria-hidden="true">
                    <path d="M8 4H5a1 1 0 0 0-1 1v10a1 1 0 0 0 1 1h3M13 6l4 4-4 4M17 10H8" />
                  </svg>
                  <span className="logout-text">Cerrar sesión</span>
                </button>
              </>
            ) : (
              location.pathname !== '/login' && (
                <TransitionLink to="/login" state={{ from: location.pathname }} className="btn btn-primary btn-small">
                  Iniciar sesión
                </TransitionLink>
              )
            )}
          </div>
          <AccessibilityMenu />
        </div>
      </header>
      {!online && (
        <p role="status" className="offline-banner">
          Sin conexión. Puedes seguir viendo lo que ya cargó; reservar y registrar se activan al volver la conexión.
        </p>
      )}

      <main id="main" className="page">
        <ErrorBoundary resetKey={location.pathname}>
          <Routes>
            <Route path="/" element={<CatalogPage />} />
            <Route path="/equipment/:id" element={<ItemDetailPage />} />
            <Route path="/login" element={<LoginPage />} />
            <Route
              path="/my-reservations"
              element={
                <RequireRole role="Student">
                  <ReservationPanel
                    title="Mis reservas"
                    intro="Lo que tienes reservado o prestado aparece primero."
                    listPath="/api/reservations/mine"
                    detailBase="/api/reservations"
                    emptyText="Todavía no tienes reservas. Elige algo del catálogo y resérvalo en un clic."
                    emptyLink={{ to: '/', label: 'Ir al catálogo' }}
                    showStudent={false}
                    actions={[
                      {
                        label: 'Cancelar reserva',
                        confirmLabel: 'Confirmar cancelación',
                        path: 'cancel',
                        tone: 'danger',
                        visibleWhen: (r) => r.status === 'Reserved',
                      },
                    ]}
                  />
                </RequireRole>
              }
            />
            <Route
              path="/staff"
              element={
                <RequireRole role="Staff">
                  <ReservationPanel
                    title="Cola de reservas"
                    intro="Registra pickup y return directo desde la lista."
                    listPath="/api/staff/reservations"
                    detailBase="/api/staff/reservations"
                    emptyText="No hay reservas con ese filtro."
                    showStudent
                    statusFilter
                    actions={[
                      { label: 'Registrar pickup', path: 'pickup', tone: 'primary', visibleWhen: (r) => r.status === 'Reserved' },
                      { label: 'Registrar return', path: 'return', tone: 'primary', visibleWhen: (r) => r.status === 'CheckedOut' },
                    ]}
                  />
                </RequireRole>
              }
            />
            <Route
              path="*"
              element={
                <div role="alert" className="state-panel">
                  <p>Esta página no existe.</p>
                  <TransitionLink to="/" className="btn btn-secondary">
                    Ir al catálogo
                  </TransitionLink>
                </div>
              }
            />
          </Routes>
        </ErrorBoundary>
      </main>
    </>
  );
}
