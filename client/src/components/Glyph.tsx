/**
 * Ilustración de línea por categoría. El equipo no tiene fotos (fuera de alcance en el SRS),
 * así que cada categoría tiene su propio dibujo. Es decorativo: el nombre siempre va en texto.
 */
const paths: Record<string, JSX.Element> = {
  Camera: (
    <>
      <rect x="8" y="19" width="48" height="33" rx="7" />
      <path d="M23 19l3.5-6h11l3.5 6" />
      <circle cx="32" cy="35.5" r="10" />
      <circle cx="32" cy="35.5" r="4.5" />
      <circle cx="47.5" cy="26" r="1.6" className="glyph-fill" />
    </>
  ),
  Laptop: (
    <>
      <rect x="13" y="13" width="38" height="27" rx="3" />
      <path d="M19 19h26" opacity=".35" />
      <path d="M5 46h54l-3.5 5H8.5z" />
      <path d="M28 46h8" />
    </>
  ),
  Projector: (
    <>
      <rect x="6" y="21" width="52" height="23" rx="6" />
      <circle cx="21" cy="32.5" r="7.5" />
      <circle cx="21" cy="32.5" r="3" />
      <path d="M35 28.5h15M35 34.5h9" />
      <path d="M13 44v4.5M51 44v4.5" />
      <path d="M21 21v-5M14.5 22.5l-3-3.5M27.5 22.5l3-3.5" opacity=".45" />
    </>
  ),
  Audio: (
    <>
      <rect x="24" y="7" width="16" height="29" rx="8" />
      <path d="M24 17h5M24 23h5M24 29h5" opacity=".45" />
      <path d="M16 29a16 16 0 0 0 32 0" />
      <path d="M32 45v11M23 56h18" />
    </>
  ),
  Accessory: (
    <>
      <rect x="21" y="7" width="22" height="10" rx="2.5" />
      <path d="M32 17v13" />
      <path d="M32 30L15 57M32 30l17 27M32 30v27" />
      <path d="M22.5 45h19" opacity=".45" />
    </>
  ),
};

const fallback = (
  <>
    <rect x="12" y="16" width="40" height="34" rx="6" />
    <path d="M12 27h40M28 16v11" />
  </>
);

export function Glyph({ category, className }: { category: string; className?: string }) {
  return (
    <svg className={`glyph ${className ?? ''}`} viewBox="0 0 64 64" aria-hidden="true" focusable="false">
      {paths[category] ?? fallback}
    </svg>
  );
}

/** Clase con el tono de fondo de cada categoría (ver styles.css). */
export function tintClass(category: string) {
  return `tint-${category in paths ? category.toLowerCase() : 'other'}`;
}
