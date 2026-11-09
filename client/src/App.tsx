import { NavLink, Navigate, Route, Routes, useNavigate } from 'react-router-dom';
import { useAuth } from './auth/AuthContext';
import { ReservationPanel } from './components/ReservationPanel';
import { CatalogPage } from './pages/CatalogPage';
import { ItemDetailPage } from './pages/ItemDetailPage';
import { LoginPage } from './pages/LoginPage';

function RequireRole({ role, children }: { role: 'Student' | 'Staff'; children: JSX.Element }) {
  const { me, loading } = useAuth();
  if (loading) return <p role="status">Cargando…</p>;
  // Solo navegación: el servidor responde 401/403 igual si alguien llama al API directamente.
  if (!me) return <Navigate to="/login" replace />;
  if (me.role !== role) return <p role="alert">Tu rol no tiene acceso a esta página.</p>;
  return children;
}

export function App() {
  const { me, logout } = useAuth();
  const navigate = useNavigate();

  return (
    <>
      <header className="topbar">
        <strong>CELD</strong>
        <nav aria-label="Principal">
          <NavLink to="/" end>
            Catálogo
          </NavLink>
          {me?.role === 'Student' && <NavLink to="/my-reservations">Mis reservas</NavLink>}
          {me?.role === 'Staff' && <NavLink to="/staff">Cola de Staff</NavLink>}
        </nav>
        <div className="session">
          {me ? (
            <>
              <span>
                {me.displayName} · rol: {me.role}
              </span>
              <button
                type="button"
                onClick={async () => {
                  await logout();
                  navigate('/');
                }}
              >
                Cerrar sesión
              </button>
            </>
          ) : (
            <NavLink to="/login">Iniciar sesión</NavLink>
          )}
        </div>
      </header>

      <main>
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
                  listPath="/api/reservations/mine"
                  detailBase="/api/reservations"
                  emptyText="Todavía no tienes reservas."
                  showStudent={false}
                  actions={[{ label: 'Cancelar reserva', path: 'cancel', visibleWhen: (r) => r.status === 'Reserved' }]}
                />
              </RequireRole>
            }
          />
          <Route
            path="/staff"
            element={
              <RequireRole role="Staff">
                <ReservationPanel
                  title="Cola de reservas (Staff)"
                  listPath="/api/staff/reservations"
                  detailBase="/api/staff/reservations"
                  emptyText="No hay reservas con ese filtro."
                  showStudent
                  statusFilter
                  actions={[
                    { label: 'Registrar pickup', path: 'pickup', visibleWhen: (r) => r.status === 'Reserved' },
                    { label: 'Registrar return', path: 'return', visibleWhen: (r) => r.status === 'CheckedOut' },
                  ]}
                />
              </RequireRole>
            }
          />
          <Route path="*" element={<p role="alert">Página no encontrada.</p>} />
        </Routes>
      </main>
    </>
  );
}
