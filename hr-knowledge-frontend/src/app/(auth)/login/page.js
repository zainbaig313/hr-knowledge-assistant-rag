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

export default function LoginPage() {
  const { login } = useAuth();
  const toast = useToast();
  const router = useRouter();

  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState({});
  const [serverError, setServerError] = useState("");
  const [submitting, setSubmitting] = useState(false);

  function validate() {
    const next = {};
    if (!email.trim() || !email.includes("@")) next.email = "Enter a valid work email.";
    if (!password) next.password = "Password is required.";
    setErrors(next);
    return Object.keys(next).length === 0;
  }

  async function handleSubmit(e) {
    e.preventDefault();
    setServerError("");
    if (!validate()) return;

    setSubmitting(true);
    try {
      const user = await login({ email: email.trim(), password });
      toast.success("Signed in", `Welcome back, ${user.fullName}`);
      router.replace("/chat");
    } catch (err) {
      setServerError(err.message || "Unable to sign in.");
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

        <h1 className={styles.title}>Sign in to your workspace</h1>
        <p className={styles.subtitle}>
          Access your company&apos;s HR policies and AI assistant.
        </p>

        <form onSubmit={handleSubmit} className={styles.form} noValidate>
          {serverError && (
            <div className={styles.errorBanner} role="alert">
              {serverError}
            </div>
          )}

          <Input
            label="Work email"
            type="email"
            autoComplete="email"
            placeholder="you@company.com"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            error={errors.email}
          />

          <Input
            label="Password"
            type="password"
            autoComplete="current-password"
            placeholder="Enter your password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            error={errors.password}
          />

          <Button type="submit" loading={submitting} loadingText="Signing in..." fullWidth>
            Sign in
          </Button>
        </form>

        <div className={styles.footer}>
          Setting up a new company?{" "}
          <Link href="/register" className={styles.link}>
            Register workspace
          </Link>
        </div>
      </div>
    </main>
  );
}
