"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { useAuth } from "@/context/AuthContext";
import Skeleton from "@/components/ui/Skeleton";

export default function HomePage() {
  const { isAuthenticated, loading } = useAuth();
  const router = useRouter();

  useEffect(() => {
    if (!loading) {
      router.replace(isAuthenticated ? "/chat" : "/login");
    }
  }, [isAuthenticated, loading, router]);

  return (
    <main style={{ minHeight: "100vh", display: "grid", placeItems: "center", padding: 24 }}>
      <div style={{ width: 260, display: "flex", flexDirection: "column", gap: 10 }}>
        <Skeleton height={22} width="60%" />
        <Skeleton height={14} width="90%" />
      </div>
    </main>
  );
}
