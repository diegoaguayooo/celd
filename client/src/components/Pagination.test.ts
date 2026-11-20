import { describe, expect, it } from 'vitest';
import { pageWindow, paginate } from './Pagination';

describe('paginación', () => {
  it('corta la lista y dice qué rango se ve', () => {
    const r = paginate([1, 2, 3, 4, 5, 6, 7], 2, 3);
    expect(r.pageItems).toEqual([4, 5, 6]);
    expect(r).toMatchObject({ page: 2, pageCount: 3, from: 4, to: 6, total: 7 });
  });

  it('si la página pedida ya no existe (la lista se achicó), muestra la última', () => {
    const r = paginate([1, 2, 3], 5, 2);
    expect(r.page).toBe(2);
    expect(r.pageItems).toEqual([3]);
  });

  it('una página inválida o una lista vacía no rompen nada', () => {
    expect(paginate([], 3, 6)).toMatchObject({ page: 1, pageCount: 1, from: 0, to: 0, pageItems: [] });
    expect(paginate([1], Number.NaN || 0, 6).page).toBe(1);
  });

  it('con muchas páginas resume el medio', () => {
    expect(pageWindow(5, 12)).toEqual([1, 'gap', 4, 5, 6, 'gap', 12]);
    expect(pageWindow(1, 12)).toEqual([1, 2, 'gap', 12]);
    expect(pageWindow(3, 5)).toEqual([1, 2, 3, 4, 5]);
  });
});
