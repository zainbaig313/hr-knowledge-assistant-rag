"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { BookOpen } from "lucide-react";
import { useAuth } from "@/context/AuthContext";
import { useToast } from "@/context/ToastContext";
import Input from "@/components/ui/Input";
import Button from "@/components/ui/Button";
import styles from "../auth.module.css";

export default function RegisterCompanyPage() {
  const { registerCompany } = useAuth();
  const toast = useToast();
  const router = useRouter();

  const [companyName, setCompanyName] = useState("");
  const [adminFullName, setAdminFullName] = useState("");
  const [adminEmail, setAdminEmail] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [submitting, setSubmitting] = useState(false);

  function validate() {
    const next = {};
    if (!companyName.trim()) next.companyName = "Company name is required.";
    if (!adminFullName.trim()) next.adminFullName = "Your full name is required.";
    if (!adminEmail.trim() || !adminEmail.includes("@")) next.adminEmail = "Enter a valid email address.";
    if (!password || password.length < 8) next.password = "Password must be at least 8 characters.";
    setErrors(next);
    return Object.keys(next).length === 0;
  }

  async function handleSubmit(e) {
    e.preventDefault();
    setServerError("");
    if (!validate()) return;

    setSubmitting(true);
    try {
      await registerCompany({
        companyName: companyName.trim(),
        adminFullName: adminFullName.trim(),
        adminEmail: adminEmail.trim(),
        password
      });
      toast.success("Workspace created", "Your company knowledge base is ready.");
      router.replace("/documents");
    } catch (err) {
      setServerError(err.message || "Registration failed.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <main className={styles.shell}>
      <div className={styles.card}>
        <div className={styles.brand}>
          <span className={styles.brandMark}>
            <BookOpen size={15} />
          </span>
          <span>HR Knowledge Base</span>
        </div>

        <h1 className={styles.title}>Create a company workspace</h1>
        <p className={styles.subtitle}>
          Register your organization and initial administrator account.
        </p>

        <form onSubmit={handleSubmit} className={styles.form} noValidate>
          {serverError && (
            <div className={styles.errorBanner} role="alert">
              {serverError}
            </div>
          )}

          <Input
            label="Company name"
            placeholder="Acme Corporation"
            value={companyName}
            onChange={(e) => setCompanyName(e.target.value)}
            error={errors.companyName}
          />

          <Input
            label="Admin full name"
            placeholder="Jordan Taylor"
            value={adminFullName}
            onChange={(e) => setAdminFullName(e.target.value)}
            error={errors.adminFullName}
          />

          <Input
            label="Admin work email"
            type="email"
            autoComplete="email"
            placeholder="jordan@acme.com"
            value={adminEmail}
            onChange={(e) => setAdminEmail(e.target.value)}
            error={errors.adminEmail}
          />

          <Input
            label="Password"
            type="password"
            autoComplete="new-password"
            placeholder="Minimum 8 characters"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            error={errors.password}
          />

          <Button type="submit" loading={submitting} loadingText="Creating workspace..." fullWidth>
            Create workspace
          </Button>
        </form>

        <div className={styles.footer}>
          Already have an account?{" "}
          <Link href="/login" className={styles.link}>
            Sign in
          </Link>
        </div>
      </div>
    </main>
  );
}
