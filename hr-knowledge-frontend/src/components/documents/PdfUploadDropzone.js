"use client";

import { useRef, useState } from "react";
import { UploadCloud } from "lucide-react";
import { MAX_PDF_BYTES } from "@/lib/constants";
import { useToast } from "@/context/ToastContext";
import Button from "@/components/ui/Button";
import styles from "./PdfUploadDropzone.module.css";

export default function PdfUploadDropzone({ onUpload, uploading }) {
  const inputRef = useRef(null);
  const toast = useToast();
  const [dragging, setDragging] = useState(false);

  function validateAndSend(file) {
    if (!file) return;
    if (!file.name.toLowerCase().endsWith(".pdf")) {
      toast.error("Invalid file type", "Only .pdf files are supported.");
      return;
    }
    if (file.size > MAX_PDF_BYTES) {
      toast.error("File too large", "Maximum PDF size is 10 MB.");
      return;
    }
    onUpload(file);
  }

  return (
    <div
      className={`${styles.dropzone} ${dragging ? styles.dragging : ""}`}
      onDragOver={(e) => {
        e.preventDefault();
        setDragging(true);
      }}
      onDragLeave={() => setDragging(false)}
      onDrop={(e) => {
        e.preventDefault();
        setDragging(false);
        validateAndSend(e.dataTransfer.files?.[0]);
      }}
    >
      <div className={styles.info}>
        <div className={styles.iconBox}>
          <UploadCloud size={20} />
        </div>
        <div>
          <div className={styles.title}>Upload HR Policy or SOP (PDF)</div>
          <div className={styles.sub}>
            Text-extractable PDFs only, up to 10 MB and 200 pages. No OCR.
          </div>
        </div>
      </div>

      <div>
        <input
          ref={inputRef}
          type="file"
          accept=".pdf,application/pdf"
          style={{ display: "none" }}
          onChange={(e) => {
            validateAndSend(e.target.files?.[0]);
            e.target.value = "";
          }}
        />
        <Button
          loading={uploading}
          loadingText="Uploading..."
          onClick={() => inputRef.current?.click()}
        >
          Select PDF
        </Button>
      </div>
    </div>
  );
}
