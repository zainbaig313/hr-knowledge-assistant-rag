"use client";

import { useEffect, useState } from "react";
import { companyApi } from "@/lib/companyApi";
import { formatDateTime } from "@/lib/formatters";
import { useAuth } from "@/context/AuthContext";
import { useToast } from "@/context/ToastContext";
import AdminGuard from "@/components/layout/AdminGuard";
import PageHeader from "@/components/ui/PageHeader";
import Input from "@/components/ui/Input";
import Button from "@/components/ui/Button";
import Skeleton from "@/components/ui/Skeleton";

export default function SettingsPage() {
  const { refreshProfile } = useAuth();
  const toast = useToast();

  const [company, setCompany] = useState(null);
  const [name, setName] = useState("");
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    let active = true;
    async function load() {
      try {
        const data = await companyApi.getMyCompany();
        if (!active) return;
        setCompany(data);
        setName(data.name || "");
      } catch (err) {
        if (active) toast.error("Failed to load settings", err.message);
      } finally {
        if (active) setLoading(false);
      }
    }
    load();
    return () => {
      active = false;
    };
  }, [toast]);

  async function handleSave(e) {
    e.preventDefault();
    if (!name.trim()) return;
    setSaving(true);
    try {
      const updated = await companyApi.updateMyCompany({ name: name.trim() });
      setCompany(updated);
      await refreshProfile();
      toast.success("Company updated");
    } catch (err) {
      toast.error("Update failed", err.message);
    } finally {
      setSaving(false);
    }
  }

  return (
    <AdminGuard>
      <PageHeader title="Company Settings" subtitle="Manage your organization profile." />

      {loading ? (
        <Skeleton height={180} width={480} />
      ) : (
        <div
          style={{
            maxWidth: 480,
            backgroundColor: "var(--bg-surface)",
            border: "1px solid var(--border)",
            borderRadius: "var(--radius-lg)",
            padding: 24
          }}
        >
          <form onSubmit={handleSave} style={{ display: "flex", flexDirection: "column", gap: 16 }}>
            <Input
              label="Company name"
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
            <Input
              label="Workspace slug"
              value={company?.slug || ""}
              disabled
              hint="Generated automatically from your initial company name."
            />
            <div style={{ fontSize: 12, color: "var(--text-muted)" }}>
              Created {formatDateTime(company?.createdAtUtc)}
            </div>
            <div>
              <Button type="submit" loading={saving} loadingText="Saving...">
                Save changes
              </Button>
            </div>
          </form>
        </div>
      )}
    </AdminGuard>
  );
}
