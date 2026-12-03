import { useEffect, useMemo, useRef, useState, type CSSProperties, type FormEvent } from 'react';
import { useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { api } from '../api/apiClient';
import type { EquipmentSummary, ReservationSummary } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { AssetTag, AsyncState, Availability, StaleNotice } from '../components/AsyncState';
import { Glyph, tintClass } from '../components/Glyph';
import { Pagination, paginate } from '../components/Pagination';
import { useToast } from '../components/Toast';
import { reserveItem } from '../reserve';
import { TransitionLink, useTransitionNavigate } from '../transitions';
import { useLoad } from '../useLoad';
import { useOnline } from '../useOnline';
import { prefersLessMotion } from '../a11yPrefs';

type LocationState = { autoReserve?: string } | null;

const PAGE_SIZE = 6;

/**
 * UC-001 / FR-CAT-001–002: catálogo público con búsqueda y filtro por categoría.
 * Búsqueda, categoría, "solo disponibles" y página viven en la URL: recargar, volver atrás
 * o compartir el enlace deja a la persona exactamente donde estaba.
 */
export function CatalogPage() {
  const { me } = useAuth();
  const toast = useToast();
  const online = useOnline();
  const location = useLocation();
  const navigate = useNavigate();
  const go = useTransitionNavigate();
  const [params, setParams] = useSearchParams();
  const searchRef = useRef<HTMLInputElement>(null);
  const gridRef = useRef<HTMLUListElement>(null);

  const search = params.get('q') ?? '';
  const category = params.get('cat') ?? '';
  const onlyAvailable = params.get('disp') === '1';
  const requestedPage = Number.parseInt(params.get('page') ?? '1', 10) || 1;

  const [searchInput, setSearchInput] = useState(search);
  const [busyId, setBusyId] = useState<string | null>(null);

  /** Cambia filtros en la URL. Cambiar un filtro siempre vuelve a la página 1. */
  function setFilter(changes: Record<string, string | null>, push = false) {
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        for (const [k, v] of Object.entries(changes)) {
          if (v) next.set(k, v);
          else next.delete(k);
        }
        if (!('page' in changes)) next.delete('page');
        return next;
      },
      { replace: !push, state: location.state },
    );
  }

  const { data, error, loading, reload } = useLoad(
    () => {
      const qs = new URLSearchParams();
      if (search) qs.set('search', search);
      if (category) qs.set('category', category);
      const q = qs.toString();
      return api.get<EquipmentSummary[]>(`/api/equipment${q ? `?${q}` : ''}`);
    },
    [search, category],
    { cacheKey: `equipment?${search}|${category}` },
  );

  // Las categorías (y cuántos hay de cada una) salen de la lista completa sin filtrar.
  const all = useLoad(() => api.get<EquipmentSummary[]>('/api/equipment'), [], { cacheKey: 'equipment?|' });
  const categories = useMemo(() => {
    const counts = new Map<string, number>();
    for (const i of all.data ?? []) counts.set(i.category, (counts.get(i.category) ?? 0) + 1);
    return Array.from(counts.entries()).sort(([a], [b]) => a.localeCompare(b));
  }, [all.data]);

  // Para un Student: qué items tiene reservados él mismo (para mostrar "Tu reserva").
  const isStudent = me?.role === 'Student';
  const mine = useLoad(
    () => (isStudent ? api.get<ReservationSummary[]>('/api/reservations/mine') : Promise.resolve([])),
    [isStudent],
  );
  const mineActive = useMemo(
    () => new Set((mine.data ?? []).filter((r) => r.isActive).map((r) => r.equipmentItemId)),
    [mine.data],
  );

  // Búsqueda en vivo: no hace falta pulsar Buscar (el botón sigue ahí para teclado y lectores).
  // H6-13: el temporizador compara con la URL REAL del navegador, no con `search` de este render.
  // Al hacer clic en un item, navigate() cambia la URL al instante pero React pinta el detalle
  // después (React Router hace la navegación dentro de startTransition). Si el temporizador vencía
  // en esa ventana (un equipo o un runner de CI lento), aplicaba la búsqueda con datos viejos y
  // reemplazaba la navegación al detalle: el clic "no hacía nada".
  const liveSearch = useRef<number | undefined>(undefined);
  useEffect(() => {
    liveSearch.current = window.setTimeout(() => {
      const url = new URL(window.location.href);
      if (url.pathname !== location.pathname) return; // ya salimos del catálogo
      const q = searchInput.trim();
      if (q !== (url.searchParams.get('q') ?? '')) setFilter({ q: q || null });
    }, 250);
    return () => window.clearTimeout(liveSearch.current);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [searchInput]);

  // Si la URL cambia por fuera (atrás/adelante), la caja de búsqueda la sigue.
  useEffect(() => {
    if (searchInput.trim() !== search) setSearchInput(search);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [search]);

  // "/" enfoca la búsqueda, como en las tiendas en línea.
  useEffect(() => {
    function onKey(e: KeyboardEvent) {
      const target = e.target as HTMLElement;
      if (e.key === '/' && !['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName)) {
        e.preventDefault();
        searchRef.current?.focus();
      }
    }
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  async function reserve(item: EquipmentSummary) {
    if (busyId) return; // un clic a la vez: nada de reservas dobles por doble clic
    setBusyId(item.id);
    try {
      toast(await reserveItem(item.id));
    } finally {
      setBusyId(null);
      // BR-RES-007: la disponibilidad que se muestra es la del servidor.
      await Promise.all([reload(), mine.reload(), all.reload()]);
    }
  }

  // Si un visitante pulsó "Reservar" y luego inició sesión, se completa la reserva al volver.
  const pending = (location.state as LocationState)?.autoReserve;
  const handled = useRef(false);
  useEffect(() => {
    if (!pending || !isStudent || handled.current || !data) return;
    handled.current = true;
    navigate(`${location.pathname}${location.search}`, { replace: true, state: null });
    const item = data.find((i) => i.id === pending);
    if (item) void reserve(item);
    else toast({ kind: 'error', text: 'Ese item ya no aparece en el catálogo. No se hizo ninguna reserva.' });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [pending, isStudent, data]);

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    window.clearTimeout(liveSearch.current); // Buscar ya aplica la búsqueda: la búsqueda en vivo pendiente sobra
    setFilter({ q: searchInput.trim() || null });
  }

  function clearFilters() {
    setSearchInput('');
    setParams(new URLSearchParams(), { replace: true });
  }

  function goToPage(p: number) {
    setFilter({ page: p > 1 ? String(p) : null }, true);
    gridRef.current?.scrollIntoView({ behavior: prefersLessMotion() ? 'auto' : 'smooth', block: 'start' });
    gridRef.current?.focus({ preventScroll: true });
  }

  const filtered = (data ?? []).filter((i) => !onlyAvailable || i.available);
  const pageInfo = paginate(filtered, requestedPage, PAGE_SIZE);
  const firstLoad = loading && !data;

  return (
    <section aria-labelledby="catalog-title" className="catalog">
      <header className="hero">
        <h1 id="catalog-title" className="display">
          Catálogo de equipo
        </h1>
        <p className="lede">Encuentra lo que necesitas, resérvalo en un clic y recógelo en el lending desk.</p>

        <form className="searchbar glass" onSubmit={onSubmit} role="search">
          <label className="searchbar-field">
            <span className="visually-hidden">Buscar por nombre</span>
            <svg className="searchbar-icon" viewBox="0 0 20 20" aria-hidden="true">
              <circle cx="8.5" cy="8.5" r="5.5" />
              <path d="M13 13l4 4" />
            </svg>
            <input
              ref={searchRef}
              type="search"
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              maxLength={100}
              placeholder="Cámaras, laptops, micrófonos…"
              aria-keyshortcuts="/"
            />
            <kbd className="searchbar-kbd" aria-hidden="true">
              /
            </kbd>
          </label>
          <button type="submit" className="btn btn-primary">
            Buscar
          </button>
        </form>

        <div className="facets">
          <div role="group" aria-label="Categoría" className="chips">
            <button type="button" className="chip" aria-pressed={category === ''} onClick={() => setFilter({ cat: null })}>
              Todas <span className="chip-count">{all.data?.length ?? ''}</span>
            </button>
            {categories.map(([c, n]) => (
              <button
                key={c}
                type="button"
                className="chip"
                aria-pressed={category === c}
                onClick={() => setFilter({ cat: category === c ? null : c })}
              >
                {c} <span className="chip-count">{n}</span>
              </button>
            ))}
          </div>
          <label className="switch">
            <input
              type="checkbox"
              role="switch"
              checked={onlyAvailable}
              onChange={(e) => setFilter({ disp: e.target.checked ? '1' : null })}
            />
            <span className="switch-track" aria-hidden="true" />
            Solo disponibles
          </label>
        </div>
      </header>

      <AsyncState
        loading={firstLoad}
        error={data ? null : error}
        empty={filtered.length === 0}
        emptyText="No hay equipo que coincida con tu búsqueda."
        emptyAction={
          <button type="button" className="btn btn-secondary" onClick={clearFilters}>
            Limpiar filtros
          </button>
        }
        loadingFallback={<SkeletonGrid />}
        onRetry={reload}
      >
        {Boolean(error) && data && <StaleNotice onRetry={reload} />}
        <ul
          ref={gridRef}
          key={pageInfo.page}
          role="list"
          tabIndex={-1}
          className={`grid${loading ? ' is-refreshing' : ''}`}
          aria-busy={loading}
          aria-label="Equipo"
        >
          {pageInfo.pageItems.map((item, index) => (
            <li key={item.id} className="tile glass" style={{ '--i': index } as CSSProperties}>
              <div className={`tile-stage ${tintClass(item.category)}`} data-vt="glyph">
                <Glyph category={item.category} />
              </div>
              <div className="tile-body">
                <h2 className="tile-title" data-vt="title">
                  <TransitionLink
                    to={`/equipment/${item.id}`}
                    state={{ item }}
                    className="tile-link"
                    onBeforeTransition={(e) => {
                      const tile = e.currentTarget.closest('.tile');
                      tile?.querySelector<HTMLElement>('[data-vt="glyph"]')?.style.setProperty('view-transition-name', 'item-stage');
                      tile?.querySelector<HTMLElement>('[data-vt="title"]')?.style.setProperty('view-transition-name', 'item-title');
                    }}
                  >
                    {item.name}
                  </TransitionLink>
                </h2>
                <p className="tile-meta">
                  <span>{item.category}</span>
                  <AssetTag code={item.assetCode} />
                </p>
                <div className="tile-foot">
                  {mineActive.has(item.id) ? <span className="avail is-mine">Tu reserva</span> : <Availability available={item.available} />}
                  {isStudent && item.available && (
                    <button
                      type="button"
                      className="btn btn-primary btn-small tile-action"
                      disabled={busyId !== null || !online}
                      title={online ? undefined : 'Sin conexión'}
                      onClick={() => reserve(item)}
                    >
                      {busyId === item.id ? 'Reservando…' : 'Reservar'}
                      <span className="visually-hidden"> {item.name}</span>
                    </button>
                  )}
                  {!me && item.available && (
                    <button
                      type="button"
                      className="btn btn-secondary btn-small tile-action"
                      onClick={() => go('/login', { state: { from: `/${location.search}`, reserve: item.id } })}
                    >
                      Reservar<span className="visually-hidden"> {item.name} (inicia sesión)</span>
                    </button>
                  )}
                </div>
              </div>
            </li>
          ))}
        </ul>
        <Pagination {...pageInfo} noun="items" onChange={goToPage} />
      </AsyncState>
    </section>
  );
}

function SkeletonGrid() {
  return (
    <ul className="grid" aria-hidden="true">
      {Array.from({ length: PAGE_SIZE }, (_, i) => (
        <li key={i} className="tile glass is-skeleton">
          <div className="tile-stage" />
          <div className="tile-body">
            <span className="skel skel-title" />
            <span className="skel skel-line" />
            <span className="skel skel-line short" />
          </div>
        </li>
      ))}
    </ul>
  );
}
