/**
 * Fondo de la app: una escena del lending desk (repisas con equipo, columnas, mostrador y luces)
 * dibujada en SVG y desenfocada con CSS, para que las piezas de vidrio esmerilado tengan algo
 * detrás. Los colores salen de la paleta (variables --scene-*). Es decorativo.
 */
export function Backdrop() {
  const light = (v: string) => ({ stopColor: `var(${v})` });
  return (
    <div className="backdrop" aria-hidden="true">
      <svg viewBox="0 0 1600 1000" preserveAspectRatio="xMidYMid slice" focusable="false">
        <defs>
          <radialGradient id="bd-lamp">
            <stop offset="0" style={light('--scene-light-a')} stopOpacity="0.95" />
            <stop offset="1" style={light('--scene-light-a')} stopOpacity="0" />
          </radialGradient>
          <radialGradient id="bd-glow">
            <stop offset="0" style={light('--scene-light-b')} stopOpacity="0.9" />
            <stop offset="1" style={light('--scene-light-b')} stopOpacity="0" />
          </radialGradient>
          <radialGradient id="bd-soft">
            <stop offset="0" style={light('--scene-light-c')} stopOpacity="0.85" />
            <stop offset="1" style={light('--scene-light-c')} stopOpacity="0" />
          </radialGradient>
          <linearGradient id="bd-floor" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0" style={light('--scene-desk')} stopOpacity="0.6" />
            <stop offset="1" style={light('--scene-desk')} stopOpacity="1" />
          </linearGradient>
        </defs>

        <rect width="1600" height="1000" className="sc-base" />

        {/* Columnas y ventanales del fondo */}
        <rect x="60" y="0" width="120" height="1000" className="sc-col" />
        <rect x="340" y="0" width="70" height="1000" className="sc-col sc-dim" />
        <rect x="1210" y="0" width="90" height="1000" className="sc-col sc-dim" />
        <rect x="1420" y="0" width="150" height="1000" className="sc-col" />
        <rect x="560" y="40" width="480" height="230" rx="8" className="sc-window" />

        {/* Repisas con equipo */}
        <rect x="200" y="330" width="1220" height="14" className="sc-shelf" />
        <rect x="200" y="520" width="1220" height="14" className="sc-shelf" />
        <g className="sc-object">
          {/* cámara */}
          <rect x="260" y="270" width="110" height="60" rx="12" />
          <circle cx="315" cy="300" r="26" className="sc-lens" />
          {/* laptop */}
          <path d="M470 330l20-70h150l20 70z" />
          {/* proyector */}
          <rect x="760" y="282" width="150" height="48" rx="12" />
          <circle cx="795" cy="306" r="16" className="sc-lens" />
          {/* micrófono */}
          <rect x="1010" y="236" width="34" height="70" rx="17" />
          <rect x="1022" y="306" width="10" height="24" />
          {/* trípode */}
          <path d="M1200 210h50v18h-50zM1222 228l-40 102h10l33-80 33 80h10l-40-102z" />
          {/* fila de abajo */}
          <rect x="290" y="458" width="150" height="62" rx="10" />
          <rect x="520" y="440" width="70" height="80" rx="10" />
          <rect x="660" y="470" width="200" height="50" rx="10" />
          <rect x="940" y="452" width="110" height="68" rx="14" />
          <circle cx="995" cy="486" r="22" className="sc-lens" />
          <rect x="1150" y="466" width="160" height="54" rx="10" />
        </g>

        {/* Mostrador del lending desk */}
        <rect x="0" y="760" width="1600" height="240" fill="url(#bd-floor)" />
        <rect x="0" y="756" width="1600" height="8" className="sc-edge" />

        {/* Luces (bokeh) */}
        <circle cx="1080" cy="640" r="260" fill="url(#bd-lamp)" opacity="0.75" />
        <circle cx="250" cy="180" r="220" fill="url(#bd-glow)" opacity="0.7" />
        <circle cx="1450" cy="300" r="180" fill="url(#bd-glow)" opacity="0.65" />
        <circle cx="760" cy="150" r="200" fill="url(#bd-soft)" opacity="0.45" />
        <circle cx="560" cy="840" r="70" fill="url(#bd-lamp)" opacity="0.8" />
        <circle cx="880" cy="880" r="46" fill="url(#bd-lamp)" opacity="0.7" />
        <circle cx="1320" cy="820" r="58" fill="url(#bd-soft)" opacity="0.6" />
        <circle cx="140" cy="860" r="90" fill="url(#bd-glow)" opacity="0.55" />
        <circle cx="1530" cy="620" r="40" fill="url(#bd-lamp)" opacity="0.6" />
      </svg>
    </div>
  );
}
