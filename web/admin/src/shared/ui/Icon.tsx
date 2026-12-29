import icons from "@config/icons.json";

const known: Record<string, string[]> = { ...icons.own, ...icons.lucide };
const dangers: Record<string, string> = icons.dangers;

export type IconName = keyof typeof icons.own | keyof typeof icons.lucide;

export const dangerIcon = (type: string) => (dangers[type] ?? icons.unknownDanger) as IconName;

const Lines = ({ name }: { name: IconName }) => known[name]?.map((line) => <path key={line} d={line} />);

export function Icon({ name, size = "normal" }: { name: IconName; size?: "small" | "normal" | "large" }) {
  return (
    <svg className={`icon ${size}`} viewBox="0 0 24 24" aria-hidden="true">
      <Lines name={name} />
    </svg>
  );
}

interface SignProps {
  type: string;
  name: string;
  size?: "small" | "normal" | "large";
  isQuiet?: boolean;
}

export function Sign({ type, name, size = "normal", isQuiet = false }: SignProps) {
  return (
    <svg
      className={`sign ${size}${isQuiet ? " quiet" : ""}`}
      viewBox="0 0 48 48"
      role="img"
      aria-label={name}
    >
      <rect x="7" y="7" width="34" height="34" rx="5" transform="rotate(45 24 24)" />
      <g transform="translate(14.4 14.4) scale(0.8)">
        <Lines name={dangerIcon(type)} />
      </g>
    </svg>
  );
}
