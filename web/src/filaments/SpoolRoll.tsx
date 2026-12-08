/** A drawn spool in the colour of the filament; the winding shrinks with the rest. */
export default function SpoolRoll({ color, fill }: { color: string; fill: number }) {
  const hub = 16;
  const full = 40;
  // The area of the ring corresponds to the amount of filament.
  const share = Math.min(1, Math.max(0, fill));
  const radius = Math.sqrt(hub * hub + share * (full * full - hub * hub));

  return (
    <svg className="card-picture" viewBox="0 0 100 100" aria-hidden="true">
      <g fill="none" stroke="var(--ink-soft)" strokeWidth="1">
        <circle cx="50" cy="50" r="45" />
        <circle cx="50" cy="50" r={full} strokeDasharray="2 3" opacity="0.5" />
        <circle cx="50" cy="50" r={radius} fill={color} />
        <circle cx="50" cy="50" r={hub} fill="var(--paper-deep)" />
        <circle cx="50" cy="50" r="6" />
        <circle cx="50" cy="39.5" r="2.5" />
        <circle cx="59" cy="55" r="2.5" />
        <circle cx="41" cy="55" r="2.5" />
        <path d="M50 1v8M50 91v8M1 50h8M91 50h8" opacity="0.6" />
      </g>
    </svg>
  );
}
