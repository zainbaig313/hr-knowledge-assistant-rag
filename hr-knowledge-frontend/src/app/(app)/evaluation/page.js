"use client";

import { useEffect, useState } from "react";
import { Play, BarChart3 } from "lucide-react";
import { evaluationApi } from "@/lib/evaluationApi";
import { formatDateTime, formatPercent } from "@/lib/formatters";
import { useToast } from "@/context/ToastContext";
import AdminGuard from "@/components/layout/AdminGuard";
import PageHeader from "@/components/ui/PageHeader";
import Button from "@/components/ui/Button";
import Badge from "@/components/ui/Badge";
import DataTable from "@/components/ui/DataTable";
import EmptyState from "@/components/ui/EmptyState";
import Skeleton from "@/components/ui/Skeleton";

export default function EvaluationPage() {
  const toast = useToast();
  const [report, setReport] = useState(null);
  const [loading, setLoading] = useState(true);
  const [running, setRunning] = useState(false);

  useEffect(() => {
    let active = true;
    async function loadLast() {
      try {
        const res = await evaluationApi.getResults();
        if (active) setReport(res);
      } catch {
        // 404 is expected if no evaluation has run yet
      } finally {
        if (active) setLoading(false);
      }
    }
    loadLast();
    return () => {
      active = false;
    };
  }, []);

  async function handleRun() {
    setRunning(true);
    try {
      const res = await evaluationApi.run();
      setReport(res);
      toast.success("Evaluation complete", `${res.totalCases} test cases evaluated.`);
    } catch (err) {
      toast.error("Evaluation failed", err.message);
    } finally {
      setRunning(false);
    }
  }

  const columns = [
    {
      key: "id",
      header: "Case",
      render: (r) => <span style={{ fontFamily: "var(--font-mono)", fontSize: 12 }}>{r.id}</span>
    },
    { key: "question", header: "Question" },
    {
      key: "outcome",
      header: "Result",
      render: (r) => {
        if (r.expectNoAnswer) {
          return (
            <Badge tone={r.noAnswerHandledCorrectly ? "success" : "danger"}>
              {r.noAnswerHandledCorrectly ? "No-answer OK" : "False positive"}
            </Badge>
          );
        }
        return (
          <Badge tone={r.citationMatched ? "success" : r.retrievalHit ? "warning" : "danger"}>
            {r.citationMatched ? "Citation match" : r.retrievalHit ? "Doc hit only" : "Miss"}
          </Badge>
        );
      }
    },
    {
      key: "topDocumentName",
      header: "Top Retrieved",
      render: (r) =>
        r.topDocumentName ? (
          <span style={{ fontFamily: "var(--font-mono)", fontSize: 12 }}>
            {r.topDocumentName} (p. {r.topPageNumber})
          </span>
        ) : (
          "—"
        )
    }
  ];

  return (
    <AdminGuard>
      <PageHeader
        title="RAG Evaluation"
        subtitle="Measure retrieval hit rate, page citation accuracy, and no-answer handling."
        actions={
          <Button onClick={handleRun} loading={running} loadingText="Running...">
            <Play size={14} />
            Run evaluation
          </Button>
        }
      />

      {loading ? (
        <Skeleton height={180} />
      ) : !report ? (
        <EmptyState
          icon={<BarChart3 size={20} />}
          title="No evaluation run yet"
          description="Run the HR evaluation dataset against your company's indexed documents."
          action={
            <Button onClick={handleRun} loading={running}>
              Run evaluation
            </Button>
          }
        />
      ) : (
        <div style={{ display: "flex", flexDirection: "column", gap: 20 }}>
          <div
            style={{
              display: "grid",
              gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))",
              gap: 14
            }}
          >
            {[
              { label: "Retrieval Hit Rate", value: formatPercent(report.retrievalHitRate) },
              { label: "Citation Match Rate", value: formatPercent(report.citationMatchRate) },
              { label: "No-Answer Accuracy", value: formatPercent(report.noAnswerAccuracy) },
              { label: "Last Executed", value: formatDateTime(report.executedAtUtc), small: true }
            ].map((stat) => (
              <div
                key={stat.label}
                style={{
                  padding: 16,
                  backgroundColor: "var(--bg-surface)",
                  border: "1px solid var(--border)",
                  borderRadius: "var(--radius-lg)"
                }}
              >
                <div style={{ fontSize: 12, color: "var(--text-secondary)" }}>{stat.label}</div>
                <div
                  style={{
                    marginTop: 6,
                    fontSize: stat.small ? 14 : 24,
                    fontWeight: 600,
                    fontFamily: stat.small ? "var(--font-sans)" : "var(--font-mono)"
                  }}
                >
                  {stat.value}
                </div>
              </div>
            ))}
          </div>

          <DataTable columns={columns} rows={report.results || []} rowKey="id" />
        </div>
      )}
    </AdminGuard>
  );
}
