import { useMemo, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api/apiClient';
import type { EquipmentSummary } from '../api/types';
import { AsyncState } from '../components/AsyncState';
import { useLoad } from '../useLoad';

/** UC-001 / FR-CAT-001–002: catálogo público con búsqueda y filtro por categoría. */
export function CatalogPage() {
  const [searchInput, setSearchInput] = useState('');
  const [filters, setFilters] = useState({ search: '', category: '' });

  const { data, error, loading, reload } = useLoad(() => {
    const params = new URLSearchParams();
    if (filters.search) params.set('search', filters.search);
    if (filters.category) params.set('category', filters.category);
    const qs = params.toString();
    return api.get<EquipmentSummary[]>(`/api/equipment${qs ? `?${qs}` : ''}`);
  }, [filters]);

  // Las categorías salen de la lista completa sin filtrar.
  const all = useLoad(() => api.get<EquipmentSummary[]>('/api/equipment'), []);
  const categories = useMemo(
    () => Array.from(new Set((all.data ?? []).map((i) => i.category))).sort(),
    [all.data],
  );

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    setFilters((f) => ({ ...f, search: searchInput.trim() }));
  }

  return (
    <section aria-labelledby="catalog-title">
      <h1 id="catalog-title">Catálogo de equipo</h1>

      <form className="filters" onSubmit={onSubmit} role="search">
        <label>
          Buscar por nombre
          <input value={searchInput} onChange={(e) => setSearchInput(e.target.value)} maxLength={100} />
        </label>
        <label>
          Categoría
          <select value={filters.category} onChange={(e) => setFilters((f) => ({ ...f, category: e.target.value }))}>
            <option value="">Todas</option>
            {categories.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </label>
        <button type="submit">Buscar</button>
      </form>

      <AsyncState loading={loading} error={error} empty={(data ?? []).length === 0} emptyText="No hay equipo que coincida con tu búsqueda." onRetry={reload}>
        <table>
          <caption className="visually-hidden">Equipo disponible y no disponible</caption>
          <thead>
            <tr>
              <th scope="col">Nombre</th>
              <th scope="col">Categoría</th>
              <th scope="col">Código</th>
              <th scope="col">Estado</th>
            </tr>
          </thead>
          <tbody>
            {(data ?? []).map((item) => (
              <tr key={item.id}>
                <td>
                  <Link to={`/equipment/${item.id}`}>{item.name}</Link>
                </td>
                <td>{item.category}</td>
                <td>{item.assetCode}</td>
                <td>{item.available ? 'Available' : 'Unavailable'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </AsyncState>
    </section>
  );
}
