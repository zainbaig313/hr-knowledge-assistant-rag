"use client";

import { useCallback, useEffect, useState } from "react";
import { UserPlus, Edit3, UserX, Users } from "lucide-react";
import { companyApi } from "@/lib/companyApi";
import { USER_ROLE, USER_ROLE_LABELS } from "@/lib/constants";
import { formatDateTime } from "@/lib/formatters";
import { useAuth } from "@/context/AuthContext";
import { useToast } from "@/context/ToastContext";
import AdminGuard from "@/components/layout/AdminGuard";
import PageHeader from "@/components/ui/PageHeader";
import DataTable from "@/components/ui/DataTable";
import Badge from "@/components/ui/Badge";
import Button from "@/components/ui/Button";
import Input from "@/components/ui/Input";
import Toggle from "@/components/ui/Toggle";
import Tabs from "@/components/ui/Tabs";
import Modal from "@/components/ui/Modal";
import ConfirmDialog from "@/components/ui/ConfirmDialog";
import EmptyState from "@/components/ui/EmptyState";
import Skeleton from "@/components/ui/Skeleton";

export default function TeamPage() {
  const { user: currentUser } = useAuth();
  const toast = useToast();

  const [employees, setEmployees] = useState([]);
  const [loading, setLoading] = useState(true);

  const [createOpen, setCreateOpen] = useState(false);
  const [createForm, setCreateForm] = useState({
    fullName: "",
    email: "",
    temporaryPassword: "",
    role: USER_ROLE.EMPLOYEE
  });
  const [creating, setCreating] = useState(false);

  const [editTarget, setEditTarget] = useState(null);
  const [editForm, setEditForm] = useState({
    fullName: "",
    role: USER_ROLE.EMPLOYEE,
    isActive: true
  });
  const [savingEdit, setSavingEdit] = useState(false);

  const [deactivateTarget, setDeactivateTarget] = useState(null);
  const [deactivating, setDeactivating] = useState(false);

  const loadEmployees = useCallback(async () => {
    try {
      const data = await companyApi.listEmployees();
      setEmployees(data || []);
    } catch (err) {
      toast.error("Failed to load team", err.message);
    } finally {
      setLoading(false);
    }
  }, [toast]);

  useEffect(() => {
    loadEmployees();
  }, [loadEmployees]);

  async function handleCreate(e) {
    e.preventDefault();
    if (!createForm.fullName.trim() || !createForm.email.trim() || createForm.temporaryPassword.length < 8) {
      toast.error("Validation error", "Provide full name, valid email, and 8+ character password.");
      return;
    }
    setCreating(true);
    try {
      await companyApi.createEmployee(createForm);
      toast.success("Member added", `${createForm.fullName} can now sign in.`);
      setCreateOpen(false);
      setCreateForm({ fullName: "", email: "", temporaryPassword: "", role: USER_ROLE.EMPLOYEE });
      await loadEmployees();
    } catch (err) {
      toast.error("Could not create member", err.message);
    } finally {
      setCreating(false);
    }
  }

  function openEdit(emp) {
    setEditTarget(emp);
    setEditForm({
      fullName: emp.fullName,
      role: emp.role,
      isActive: emp.isActive
    });
  }

  async function handleEdit(e) {
    e.preventDefault();
    if (!editTarget || !editForm.fullName.trim()) return;
    setSavingEdit(true);
    try {
      await companyApi.updateEmployee(editTarget.id, editForm);
      toast.success("Member updated");
      setEditTarget(null);
      await loadEmployees();
    } catch (err) {
      toast.error("Update failed", err.message);
    } finally {
      setSavingEdit(false);
    }
  }

  async function handleDeactivate() {
    if (!deactivateTarget) return;
    setDeactivating(true);
    try {
      await companyApi.deactivateEmployee(deactivateTarget.id);
      toast.success("Account deactivated", `${deactivateTarget.fullName} can no longer sign in.`);
      setDeactivateTarget(null);
      await loadEmployees();
    } catch (err) {
      toast.error("Deactivation failed", err.message);
    } finally {
      setDeactivating(false);
    }
  }

  const columns = [
    { key: "fullName", header: "Name" },
    { key: "email", header: "Email" },
    {
      key: "role",
      header: "Role",
      render: (row) => (
        <Badge tone={row.role === USER_ROLE.COMPANY_ADMIN ? "accent" : "neutral"}>
          {USER_ROLE_LABELS[row.role] || "Employee"}
        </Badge>
      )
    },
    {
      key: "isActive",
      header: "Status",
      render: (row) => (
        <Badge tone={row.isActive ? "success" : "danger"}>
          {row.isActive ? "Active" : "Inactive"}
        </Badge>
      )
    },
    {
      key: "createdAtUtc",
      header: "Joined",
      render: (row) => formatDateTime(row.createdAtUtc)
    },
    {
      key: "actions",
      header: "",
      render: (row) => (
        <div style={{ display: "flex", justifyContent: "flex-end", gap: 6 }}>
          <Button variant="ghost" size="sm" onClick={() => openEdit(row)} aria-label={`Edit ${row.fullName}`}>
            <Edit3 size={14} />
          </Button>
          {row.isActive && row.id !== currentUser?.userId && (
            <Button
              variant="ghost"
              size="sm"
              onClick={() => setDeactivateTarget(row)}
              aria-label={`Deactivate ${row.fullName}`}
            >
              <UserX size={14} color="var(--danger)" />
            </Button>
          )}
        </div>
      )
    }
  ];

  return (
    <AdminGuard>
      <PageHeader
        title="Team"
        subtitle="Manage employees and administrators in your company."
        actions={
          <Button onClick={() => setCreateOpen(true)}>
            <UserPlus size={15} />
            Add member
          </Button>
        }
      />

      {loading ? (
        <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
          <Skeleton height={44} />
          <Skeleton height={52} />
        </div>
      ) : employees.length === 0 ? (
        <EmptyState
          icon={<Users size={20} />}
          title="No team members yet"
          description="Add employees so they can query your company's HR knowledge base."
        />
      ) : (
        <DataTable columns={columns} rows={employees} rowKey="id" />
      )}

      <Modal
        open={createOpen}
        onClose={() => setCreateOpen(false)}
        title="Add team member"
        footer={
          <>
            <Button variant="secondary" onClick={() => setCreateOpen(false)}>
              Cancel
            </Button>
            <Button type="submit" form="create-emp-form" loading={creating}>
              Create account
            </Button>
          </>
        }
      >
        <form id="create-emp-form" onSubmit={handleCreate} style={{ display: "flex", flexDirection: "column", gap: 14 }}>
          <Input
            label="Full name"
            value={createForm.fullName}
            onChange={(e) => setCreateForm((p) => ({ ...p, fullName: e.target.value }))}
            placeholder="Alex Rivera"
          />
          <Input
            label="Work email"
            type="email"
            value={createForm.email}
            onChange={(e) => setCreateForm((p) => ({ ...p, email: e.target.value }))}
            placeholder="alex@company.com"
          />
          <Input
            label="Temporary password"
            type="password"
            value={createForm.temporaryPassword}
            onChange={(e) => setCreateForm((p) => ({ ...p, temporaryPassword: e.target.value }))}
            placeholder="Minimum 8 characters"
          />
          <div>
            <div style={{ fontSize: 13, fontWeight: 500, marginBottom: 6 }}>Role</div>
            <Tabs
              value={createForm.role}
              onChange={(role) => setCreateForm((p) => ({ ...p, role }))}
              items={[
                { value: USER_ROLE.EMPLOYEE, label: "Employee" },
                { value: USER_ROLE.COMPANY_ADMIN, label: "Company Admin" }
              ]}
            />
          </div>
        </form>
      </Modal>

      <Modal
        open={Boolean(editTarget)}
        onClose={() => setEditTarget(null)}
        title="Edit team member"
        footer={
          <>
            <Button variant="secondary" onClick={() => setEditTarget(null)}>
              Cancel
            </Button>
            <Button type="submit" form="edit-emp-form" loading={savingEdit}>
              Save changes
            </Button>
          </>
        }
      >
        <form id="edit-emp-form" onSubmit={handleEdit} style={{ display: "flex", flexDirection: "column", gap: 14 }}>
          <Input
            label="Full name"
            value={editForm.fullName}
            onChange={(e) => setEditForm((p) => ({ ...p, fullName: e.target.value }))}
          />
          <div>
            <div style={{ fontSize: 13, fontWeight: 500, marginBottom: 6 }}>Role</div>
            <Tabs
              value={editForm.role}
              onChange={(role) => setEditForm((p) => ({ ...p, role }))}
              items={[
                { value: USER_ROLE.EMPLOYEE, label: "Employee" },
                { value: USER_ROLE.COMPANY_ADMIN, label: "Company Admin" }
              ]}
            />
          </div>
          <Toggle
            checked={editForm.isActive}
            onChange={(isActive) => setEditForm((p) => ({ ...p, isActive }))}
            label="Account active"
          />
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(deactivateTarget)}
        onClose={() => setDeactivateTarget(null)}
        onConfirm={handleDeactivate}
        title="Deactivate member"
        description={`Deactivate ${deactivateTarget?.fullName}? All active refresh tokens will be revoked.`}
        confirmLabel="Deactivate"
        destructive
        loading={deactivating}
      />
    </AdminGuard>
  );
}
