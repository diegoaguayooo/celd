/** Números de página a mostrar: siempre la primera, la última y las vecinas; el resto se resume. */
export function pageWindow(page: number, pageCount: number): (number | 'gap')[] {
  if (pageCount <= 7) return Array.from({ length: pageCount }, (_, i) => i + 1);
  const pages = new Set([1, pageCount, page - 1, page, page + 1]);
  const sorted = [...pages].filter((p) => p >= 1 && p <= pageCount).sort((a, b) => a - b);
  const out: (number | 'gap')[] = [];
  sorted.forEach((p, i) => {
    if (i > 0 && p - sorted[i - 1] > 1) out.push('gap');
    out.push(p);
  });
  return out;
}

/** Corta una lista en páginas. La página pedida se ajusta si ya no existe (p. ej. tras filtrar). */
export function paginate<T>(items: T[], page: number, pageSize: number) {
  const pageCount = Math.max(1, Math.ceil(items.length / pageSize));
  const current = Math.min(Math.max(1, page), pageCount);
  const start = (current - 1) * pageSize;
  return {
    pageItems: items.slice(start, start + pageSize),
    page: current,
    pageCount,
    from: items.length === 0 ? 0 : start + 1,
    to: Math.min(start + pageSize, items.length),
    total: items.length,
  };
}

export function Pagination(props: {
  page: number;
  pageCount: number;
  from: number;
  to: number;
  total: number;
  noun: string;
  onChange: (page: number) => void;
}) {
  const { page, pageCount } = props;
  return (
    <nav className="pager" aria-label={`Páginas de ${props.noun}`}>
      <p className="pager-range" aria-live="polite">
        {props.from}–{props.to} de {props.total} {props.noun}
      </p>
      {pageCount > 1 && (
        <div className="pager-controls">
          <button type="button" className="pager-step" disabled={page <= 1} onClick={() => props.onChange(page - 1)}>
            <svg viewBox="0 0 16 16" aria-hidden="true">
              <path d="M10 3L5 8l5 5" />
            </svg>
            <span className="visually-hidden">Página anterior</span>
          </button>
          {pageWindow(page, pageCount).map((p, i) =>
            p === 'gap' ? (
              <span key={`gap-${i}`} className="pager-gap" aria-hidden="true">
                …
              </span>
            ) : (
              <button
                key={p}
                type="button"
                className="pager-page"
                aria-current={p === page ? 'page' : undefined}
                onClick={() => props.onChange(p)}
              >
                <span className="visually-hidden">Página </span>
                {p}
              </button>
            ),
          )}
          <button type="button" className="pager-step" disabled={page >= pageCount} onClick={() => props.onChange(page + 1)}>
            <span className="visually-hidden">Página siguiente</span>
            <svg viewBox="0 0 16 16" aria-hidden="true">
              <path d="M6 3l5 5-5 5" />
            </svg>
          </button>
        </div>
      )}
    </nav>
  );
}
