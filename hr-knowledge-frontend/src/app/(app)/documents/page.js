"use client";

import { useCallback, useEffect, useState } from "react";
import { FileText, Trash2, Eye, RefreshCw, AlertTriangle } from "lucide-react";
import { documentsApi } from "@/lib/documentsApi";
import { DOCUMENT_STATUS, DOCUMENT_STATUS_META } from "@/lib/constants";
import { formatBytes, formatDateTime } from "@/lib/formatters";
import { useToast } from "@/context/ToastContext";
import AdminGuard from "@/components/layout/AdminGuard";
import PageHeader from "@/components/ui/PageHeader";
import DataTable from "@/components/ui/DataTable";
import Badge from "@/components/ui/Badge";
import Button from "@/components/ui/Button";
import Modal from "@/components/ui/Modal";
import ConfirmDialog from "@/components/ui/ConfirmDialog";
import EmptyState from "@/components/ui/EmptyState";
import Skeleton from "@/components/ui/Skeleton";
import PdfUploadDropzone from "@/components/documents/PdfUploadDropzone";

export default function DocumentsPage() {
  const toast = useToast();
  const [docs, setDocs] = useState([]);
  const [loading, setLoading] = useState(true);
  const [uploading, setUploading] = useState(false);
  const [detailDoc, setDetailDoc] = useState(null);
  const [deleteTarget, setDeleteTarget] = useState(null);
  const [deleting, setDeleting] = useState(false);

  const loadDocuments = useCallback(async () => {
    try {
      const data = await documentsApi.list();
      setDocs(data || []);
    } catch (err) {
      toast.error("Failed to load documents", err.message);
    } finally {
      setLoading(false);
    }
  }, [toast]);

  useEffect(() => {
    loadDocuments();
  }, [loadDocuments]);

  // Poll documents that are still Uploaded or Processing
  useEffect(() => {
    const pending = docs.filter(
      (d) => d.status === DOCUMENT_STATUS.UPLOADED || d.status === DOCUMENT_STATUS.PROCESSING
    );
    if (pending.length === 0) return;

    const timer = setInterval(() => {
      loadDocuments();
    }, 3000);
    return () => clearInterval(timer);
  }, [docs, loadDocuments]);

  async function handleUpload(file) {
    setUploading(true);
    try {
      const res = await documentsApi.upload(file);
      toast.success("Upload queued", `${res.originalFileName} is processing.`);
      await loadDocuments();
    } catch (err) {
      toast.error("Upload failed", err.message);
    } finally {
      setUploading(false);
    }
  }

  async function handleInspect(doc) {
    try {
      const [full, status] = await Promise.all([
        documentsApi.getById(doc.id),
        documentsApi.getStatus(doc.id)
      ]);
      setDetailDoc({ ...full, chunkCount: status.chunkCount });
    } catch (err) {
      toast.error("Could not load details", err.message);
    }
  }

  async function handleDelete() {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await documentsApi.remove(deleteTarget.id);
      toast.success("Document deleted", `${deleteTarget.originalFileName} removed.`);
      setDocs((prev) => prev.filter((d) => d.id !== deleteTarget.id));
      setDeleteTarget(null);
    } catch (err) {
      toast.error("Delete failed", err.message);
    } finally {
      setDeleting(false);
    }
  }

  const columns = [
    {
      key: "originalFileName",
      header: "Document",
      render: (row) => (
        <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
          <FileText size={15} color="var(--text-secondary)" />
          <span style={{ fontFamily: "var(--font-mono)", fontSize: 12, fontWeight: 500 }}>
            {row.originalFileName}
          </span>
        </div>
      )
    },
    {
      key: "status",
      header: "Status",
      render: (row) => {
        const meta = DOCUMENT_STATUS_META[row.status] || { label: "Unknown", tone: "neutral" };
        return (
          <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
            <Badge tone={meta.tone}>{meta.label}</Badge>
            {row.warnings?.length > 0 && (
              <span title={`${row.warnings.length} page warning(s)`}>
                <AlertTriangle size={14} color="var(--warning)" />
              </span>
            )}
          </div>
        );
      }
    },
    {
      key: "pageCount",
      header: "Pages",
      render: (row) => (row.pageCount > 0 ? row.pageCount : "—")
    },
    {
      key: "fileSizeBytes",
      header: "Size",
      render: (row) => formatBytes(row.fileSizeBytes)
    },
    {
      key: "createdAtUtc",
      header: "Uploaded",
      render: (row) => formatDateTime(row.createdAtUtc)
    },
    {
      key: "actions",
      header: "",
      render: (row) => (
        <div style={{ display: "flex", justifyContent: "flex-end", gap: 6 }}>
          <Button variant="ghost" size="sm" onClick={() => handleInspect(row)} aria-label="View details">
            <Eye size={14} />
          </Button>
          <Button
            variant="ghost"
            size="sm"
            onClick={() => setDeleteTarget(row)}
            aria-label={`Delete ${row.originalFileName}`}
          >
            <Trash2 size={14} color="var(--danger)" />
          </Button>
        </div>
      )
    }
  ];

  return (
    <AdminGuard>
      <PageHeader
        title="Documents"
        subtitle="Upload and manage your company's HR PDFs for RAG retrieval."
        actions={
          <Button variant="secondary" size="sm" onClick={loadDocuments}>
            <RefreshCw size={14} />
            Refresh
          </Button>
        }
      />

      <PdfUploadDropzone onUpload={handleUpload} uploading={uploading} />

      {loading ? (
        <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
          <Skeleton height={44} />
          <Skeleton height={52} />
          <Skeleton height={52} />
        </div>
      ) : docs.length === 0 ? (
        <EmptyState
          icon={<FileText size={20} />}
          title="No documents uploaded yet"
          description="Upload your employee handbook, leave policy, or SOP PDFs so employees can ask questions."
        />
      ) : (
        <DataTable columns={columns} rows={docs} rowKey="id" />
      )}

      <Modal
        open={Boolean(detailDoc)}
        onClose={() => setDetailDoc(null)}
        title={detailDoc?.originalFileName || "Document details"}
        wide
      >
        {detailDoc && (
          <div style={{ display: "flex", flexDirection: "column", gap: 12, fontSize: 13 }}>
            <div>
              <strong>Status:</strong>{" "}
              <Badge tone={DOCUMENT_STATUS_META[detailDoc.status]?.tone || "neutral"}>
                {DOCUMENT_STATUS_META[detailDoc.status]?.label || "Unknown"}
              </Badge>
            </div>
            <div>
              <strong>Status message:</strong> {detailDoc.statusMessage || "—"}
            </div>
            <div>
              <strong>Pages:</strong> {detailDoc.pageCount} &nbsp;|&nbsp;{" "}
              <strong>Indexed chunks:</strong> {detailDoc.chunkCount ?? "—"} &nbsp;|&nbsp;{" "}
              <strong>Size:</strong> {formatBytes(detailDoc.fileSizeBytes)}
            </div>
            <div>
              <strong>Processed at:</strong> {formatDateTime(detailDoc.processedAtUtc)}
            </div>
            {detailDoc.warnings?.length > 0 && (
              <div
                style={{
                  padding: 12,
                  borderRadius: "var(--radius-md)",
                  backgroundColor: "var(--warning-bg)",
                  border: "1px solid var(--warning-border)",
                  color: "var(--warning)"
                }}
              >
                <strong>Warnings ({detailDoc.warnings.length}):</strong>
                <ul style={{ margin: "6px 0 0", paddingLeft: 18 }}>
                  {detailDoc.warnings.map((w, idx) => (
                    <li key={idx}>{w}</li>
                  ))}
                </ul>
              </div>
            )}
          </div>
        )}
      </Modal>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onClose={() => setDeleteTarget(null)}
        onConfirm={handleDelete}
        title="Delete document"
        description={`Delete "${deleteTarget?.originalFileName}" and all of its indexed chunks?`}
        confirmLabel="Delete"
        destructive
        loading={deleting}
      />
    </AdminGuard>
  );
}
