"use client";

import { useRouter } from "next/navigation";
import { ShieldAlert } from "lucide-react";
import { useAuth } from "@/context/AuthContext";
import EmptyState from "@/components/ui/EmptyState";
import Button from "@/components/ui/Button";

export default function AdminGuard({ children }) {
  const { isAdmin } = useAuth();
  const router = useRouter();

  if (!isAdmin) {
    return (
      <EmptyState
        icon={<ShieldAlert size={20} />}
        title="Administrator access required"
        description="This section is restricted to Company Administrators."
        action={
          <Button variant="secondary" onClick={() => router.replace("/chat")}>
            Return to HR Assistant
          </Button>
        }
      />
    );
  }

  return children;
}
