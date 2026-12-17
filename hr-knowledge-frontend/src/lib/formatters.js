export function formatBytes(bytes) {
  if (!bytes || bytes <= 0) return "0 B";
  const units = ["B", "KB", "MB", "GB"];
  const idx = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
  const value = bytes / Math.pow(1024, idx);
  return `${value.toFixed(idx === 0 ? 0 : 1)} ${units[idx]}`;
}

export function formatDateTime(isoString) {
  if (!isoString) return "—";
  const d = new Date(isoString);
  if (Number.isNaN(d.getTime())) return "—";
  return d.toLocaleString(undefined, {
    month: "short",
    day: "numeric",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit"
  });
}

export function formatPageSpan(start, end) {
  if (!start) return "";
  if (!end || start === end) return `p. ${start}`;
  return `pp. ${start}–${end}`;
}

export function formatPercent(ratio) {
  if (typeof ratio !== "number" || Number.isNaN(ratio)) return "0%";
  return `${Math.round(ratio * 100)}%`;
}
