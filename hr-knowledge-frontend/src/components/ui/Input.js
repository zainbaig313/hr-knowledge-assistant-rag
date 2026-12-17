"use client";

import { useId } from "react";
import styles from "./Input.module.css";

export default function Input({
  label,
  error,
  hint,
  className = "",
  ...props
}) {
  const id = useId();
  const inputId = props.id || id;

  return (
    <div className={`${styles.field} ${className}`}>
      {label && (
        <label htmlFor={inputId} className={styles.label}>
          {label}
        </label>
      )}
      <div className={styles.inputWrap}>
        <input
          id={inputId}
          aria-invalid={Boolean(error)}
          className={`${styles.input} ${error ? styles.inputError : ""}`}
          {...props}
        />
      </div>
      {error && <span className={styles.error} role="alert">{error}</span>}
      {!error && hint && <span className={styles.hint}>{hint}</span>}
    </div>
  );
}
