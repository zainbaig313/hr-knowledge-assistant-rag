"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import {
  BookOpen,
  MessageSquare,
  FileText,
  Users,
  BarChart3,
  Settings,
  LogOut,
  Menu,
  X
} from "lucide-react";
import { useAuth } from "@/context/AuthContext";
import { USER_ROLE_LABELS } from "@/lib/constants";
import Skeleton from "@/components/ui/Skeleton";
import styles from "@/components/layout/AppShell.module.css";

export default function AppLayout({ children }) {
  const { user, loading, isAuthenticated, isAdmin, logout } = useAuth();
  const pathname = usePathname();
  const router = useRouter();
  const [mobileOpen, setMobileOpen] = useState(false);

  useEffect(() => {
    if (!loading && !isAuthenticated) {
      router.replace("/login");
    }
  }, [loading, isAuthenticated, router]);

  useEffect(() => {
    setMobileOpen(false);
  }, [pathname]);

  if (loading || !isAuthenticated) {
    return (
      <div className={styles.shell}>
        <aside className={styles.sidebar}>
          <Skeleton height={36} style={{ marginBottom: 20 }} />
          <Skeleton height={32} style={{ marginBottom: 8 }} />
          <Skeleton height={32} style={{ marginBottom: 8 }} />
          <Skeleton height={32} />
        </aside>
        <main className={styles.main}>
          <Skeleton height={28} width={240} style={{ marginBottom: 16 }} />
          <Skeleton height={180} />
        </main>
      </div>
    );
  }

  const navItems = [
    { href: "/chat", label: "HR Assistant", icon: <MessageSquare size={16} />, adminOnly: false },
    { href: "/documents", label: "Documents", icon: <FileText size={16} />, adminOnly: true },
    { href: "/team", label: "Team", icon: <Users size={16} />, adminOnly: true },
    { href: "/evaluation", label: "Evaluation", icon: <BarChart3 size={16} />, adminOnly: true },
    { href: "/settings", label: "Settings", icon: <Settings size={16} />, adminOnly: true }
  ];

  const workspaceItems = navItems.filter((item) => !item.adminOnly);
  const adminItems = navItems.filter((item) => item.adminOnly);

  return (
    <div className={styles.shell}>
      {mobileOpen && (
        <div
          className={styles.mobileOverlay}
          onClick={() => setMobileOpen(false)}
          aria-hidden="true"
        />
      )}

      <aside className={`${styles.sidebar} ${mobileOpen ? styles.sidebarOpen : ""}`}>
        <div className={styles.brand}>
          <span className={styles.brandMark}>
            <BookOpen size={15} />
          </span>
          <div className={styles.brandText}>
            <div className={styles.companyName}>{user.companyName}</div>
            <div className={styles.appName}>HR Knowledge Base</div>
          </div>
        </div>

        <nav className={styles.nav} aria-label="Primary navigation">
          {workspaceItems.map((item) => {
            const active = pathname === item.href || pathname.startsWith(`${item.href}/`);
            return (
              <Link
                key={item.href}
                href={item.href}
                className={`${styles.navLink} ${active ? styles.navLinkActive : ""}`}
              >
                {item.icon}
                <span>{item.label}</span>
              </Link>
            );
          })}

          {isAdmin && (
            <>
              <div className={styles.navSection}>Administration</div>
              {adminItems.map((item) => {
                const active = pathname === item.href || pathname.startsWith(`${item.href}/`);
                return (
                  <Link
                    key={item.href}
                    href={item.href}
                    className={`${styles.navLink} ${active ? styles.navLinkActive : ""}`}
                  >
                    {item.icon}
                    <span>{item.label}</span>
                  </Link>
                );
              })}
            </>
          )}
        </nav>

        <div className={styles.userBox}>
          <div className={styles.userMeta}>
            <div className={styles.userName}>{user.fullName}</div>
            <div className={styles.userRole}>{USER_ROLE_LABELS[user.role] || "Member"}</div>
          </div>
          <button
            type="button"
            onClick={logout}
            className={styles.logoutBtn}
            title="Sign out"
            aria-label="Sign out"
          >
            <LogOut size={15} />
          </button>
        </div>
      </aside>

      <div className={styles.mainWrap}>
        <header className={styles.mobileHeader}>
          <span style={{ fontWeight: 600, fontSize: 14 }}>{user.companyName}</span>
          <button
            type="button"
            className={styles.menuBtn}
            onClick={() => setMobileOpen((prev) => !prev)}
            aria-label="Toggle navigation"
          >
            {mobileOpen ? <X size={17} /> : <Menu size={17} />}
          </button>
        </header>
        <main className={styles.main}>{children}</main>
      </div>
    </div>
  );
}
