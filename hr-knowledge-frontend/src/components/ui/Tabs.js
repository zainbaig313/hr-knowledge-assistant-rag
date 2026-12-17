"use client";

import styles from "./Tabs.module.css";

export default function Tabs({ items, value, onChange }) {
  return (
    <div className={styles.tabs} role="tablist">
      {items.map((item) => {
        const isActive = item.value === value;
        return (
          <button
            key={item.value}
            type="button"
            role="tab"
            aria-selected={isActive}
            onClick={() => onChange(item.value)}
            className={`${styles.tab} ${isActive ? styles.active : ""}`}
          >
            {item.label}
          </button>
        );
      })}
    </div>
  );
}
