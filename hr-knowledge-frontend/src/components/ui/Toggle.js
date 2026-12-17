"use client";

import styles from "./Toggle.module.css";

export default function Toggle({
  checked,
  onChange,
  label,
  disabled = false
}) {
  return (
    <label className={`${styles.wrap} ${disabled ? styles.disabled : ""}`}>
      <button
        type="button"
        role="switch"
        aria-checked={checked}
        disabled={disabled}
        onClick={() => onChange(!checked)}
        className={`${styles.track} ${checked ? styles.trackChecked : ""}`}
      >
        <span className={styles.thumb} />
      </button>
      {label && <span className={styles.label}>{label}</span>}
    </label>
  );
}
