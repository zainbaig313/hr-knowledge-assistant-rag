"use client";

import { useCallback, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import {
  Plus,
  Send,
  Trash2,
  FileText,
  ChevronDown,
  ChevronUp,
  MessageSquare
} from "lucide-react";
import { chatApi } from "@/lib/chatApi";
import { MESSAGE_ROLE } from "@/lib/constants";
import { formatPageSpan } from "@/lib/formatters";
import { useToast } from "@/context/ToastContext";
import Button from "@/components/ui/Button";
import ConfirmDialog from "@/components/ui/ConfirmDialog";
import EmptyState from "@/components/ui/EmptyState";
import Skeleton from "@/components/ui/Skeleton";
import styles from "./ChatWorkspace.module.css";

function CitationBlock({ citations }) {
  const [expanded, setExpanded] = useState(true);
  if (!citations || citations.length === 0) return null;

  return (
    <div className={styles.citationsWrap}>
      <button
        type="button"
        onClick={() => setExpanded((prev) => !prev)}
        className={styles.citationsToggle}
      >
        <FileText size={13} />
        <span>
          {citations.length} {citations.length === 1 ? "Source" : "Sources"} cited
        </span>
        {expanded ? <ChevronUp size={13} /> : <ChevronDown size={13} />}
      </button>

      {expanded && (
        <div className={styles.citationList}>
          {citations.map((c, idx) => (
            <div key={`${c.documentId}_${idx}`} className={styles.citationCard}>
              <div className={styles.citationHead}>
                <span className={styles.citationFile} title={c.documentName}>
                  {c.documentName}
                </span>
                <span className={styles.citationPage}>
                  {formatPageSpan(c.pageNumberStart, c.pageNumberEnd)}
                </span>
              </div>
              <p className={styles.citationExcerpt}>{c.excerpt}</p>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

export default function ChatWorkspace({ conversationId = null }) {
  const router = useRouter();
  const toast = useToast();

  const [conversations, setConversations] = useState([]);
  const [loadingList, setLoadingList] = useState(true);
  const [activeConv, setActiveConv] = useState(null);
  const [messages, setMessages] = useState([]);
  const [loadingThread, setLoadingThread] = useState(false);

  const [question, setQuestion] = useState("");
  const [sending, setSending] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState(null);
  const [deleting, setDeleting] = useState(false);

  const loadConversations = useCallback(async () => {
    try {
      const list = await chatApi.listConversations();
      setConversations(list || []);
    } catch (err) {
      toast.error("Failed to load conversations", err.message);
    } finally {
      setLoadingList(false);
    }
  }, [toast]);

  useEffect(() => {
    loadConversations();
  }, [loadConversations]);

  useEffect(() => {
    if (!conversationId) {
      setActiveConv(null);
      setMessages([]);
      return;
    }

    let active = true;
    async function loadDetail() {
      setLoadingThread(true);
      try {
        const detail = await chatApi.getConversation(conversationId);
        if (!active) return;
        setActiveConv(detail);
        setMessages(detail.messages || []);
      } catch (err) {
        if (active) {
          toast.error("Conversation unavailable", err.message);
          router.replace("/chat");
        }
      } finally {
        if (active) setLoadingThread(false);
      }
    }
    loadDetail();
    return () => {
      active = false;
    };
  }, [conversationId, router, toast]);

  async function handleAsk(e) {
    e.preventDefault();
    const trimmed = question.trim();
    if (trimmed.length < 2 || sending) return;

    const optimisticUserMsg = {
      id: `temp_${Date.now()}`,
      role: MESSAGE_ROLE.USER,
      content: trimmed,
      citations: []
    };

    setMessages((prev) => [...prev, optimisticUserMsg]);
    setQuestion("");
    setSending(true);

    try {
      const res = await chatApi.ask({
        question: trimmed,
        conversationId: conversationId || null
      });

      const assistantMsg = {
        id: res.messageId,
        role: MESSAGE_ROLE.ASSISTANT,
        content: res.answer,
        citations: res.citations || []
      };

      setMessages((prev) => [...prev, assistantMsg]);
      await loadConversations();

      if (!conversationId && res.conversationId) {
        router.push(`/chat/${res.conversationId}`);
      }
    } catch (err) {
      toast.error("Could not get an answer", err.message);
      setMessages((prev) => prev.filter((m) => m.id !== optimisticUserMsg.id));
      setQuestion(trimmed);
    } finally {
      setSending(false);
    }
  }

  async function handleDelete() {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await chatApi.deleteConversation(deleteTarget.id);
      toast.success("Conversation removed");
      setConversations((prev) => prev.filter((c) => c.id !== deleteTarget.id));
      if (conversationId === deleteTarget.id) {
        router.replace("/chat");
      }
      setDeleteTarget(null);
    } catch (err) {
      toast.error("Delete failed", err.message);
    } finally {
      setDeleting(false);
    }
  }

  return (
    <div className={styles.layout}>
      <aside className={styles.sidebar}>
        <div className={styles.sidebarTop}>
          <Button
            variant="secondary"
            size="sm"
            fullWidth
            onClick={() => router.push("/chat")}
          >
            <Plus size={14} />
            New conversation
          </Button>
        </div>

        <div className={styles.convList}>
          {loadingList ? (
            <div style={{ padding: 8, display: "flex", flexDirection: "column", gap: 8 }}>
              <Skeleton height={34} />
              <Skeleton height={34} />
              <Skeleton height={34} />
            </div>
          ) : conversations.length === 0 ? (
            <div style={{ padding: 16, fontSize: 12, color: "var(--text-muted)", textAlign: "center" }}>
              No conversations yet. Ask your first HR question.
            </div>
          ) : (
            conversations.map((conv) => {
              const isActive = conv.id === conversationId;
              return (
                <div
                  key={conv.id}
                  onClick={() => router.push(`/chat/${conv.id}`)}
                  className={`${styles.convItem} ${isActive ? styles.convActive : ""}`}
                >
                  <span className={styles.convTitle} title={conv.title}>
                    {conv.title}
                  </span>
                  <button
                    type="button"
                    className={styles.delBtn}
                    onClick={(e) => {
                      e.stopPropagation();
                      setDeleteTarget(conv);
                    }}
                    aria-label={`Delete ${conv.title}`}
                  >
                    <Trash2 size={13} />
                  </button>
                </div>
              );
            })
          )}
        </div>
      </aside>

      <section className={styles.panel}>
        <div className={styles.panelHeader}>
          <h1 className={styles.panelTitle}>
            {activeConv ? activeConv.title : "HR Policy Assistant"}
          </h1>
          <span style={{ fontSize: 12, color: "var(--text-muted)" }}>
            Grounded in company PDFs
          </span>
        </div>

        <div className={styles.messages}>
          {loadingThread ? (
            <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
              <Skeleton height={44} width="65%" style={{ alignSelf: "flex-end" }} />
              <Skeleton height={90} width="85%" />
            </div>
          ) : messages.length === 0 ? (
            <EmptyState
              icon={<MessageSquare size={20} />}
              title="Ask anything about your company's HR policies"
              description="Answers are generated strictly from your company's uploaded PDFs with page-level citations."
            />
          ) : (
            messages.map((msg) => (
              <div
                key={msg.id}
                className={`${styles.msgRow} ${
                  msg.role === MESSAGE_ROLE.USER ? styles.msgUser : styles.msgAssistant
                }`}
              >
                {msg.role === MESSAGE_ROLE.ASSISTANT && (
                  <div className={styles.assistantMeta}>HR Assistant</div>
                )}
                <div className={styles.assistantBody}>{msg.content}</div>
                {msg.role === MESSAGE_ROLE.ASSISTANT && (
                  <CitationBlock citations={msg.citations} />
                )}
              </div>
            ))
          )}
          {sending && (
            <div className={`${styles.msgRow} ${styles.msgAssistant}`}>
              <div className={styles.assistantMeta}>Searching company documents...</div>
              <Skeleton height={16} width="75%" />
              <Skeleton height={16} width="55%" />
            </div>
          )}
        </div>

        <form onSubmit={handleAsk} className={styles.composer}>
          <textarea
            className={styles.textarea}
            placeholder="Ask a question about leave, benefits, contracts, or SOPs..."
            value={question}
            onChange={(e) => setQuestion(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === "Enter" && !e.shiftKey) {
                e.preventDefault();
                handleAsk(e);
              }
            }}
            rows={1}
          />
          <Button
            type="submit"
            loading={sending}
            loadingText="Thinking"
            disabled={question.trim().length < 2}
          >
            <Send size={14} />
            Ask
          </Button>
        </form>
      </section>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onClose={() => setDeleteTarget(null)}
        onConfirm={handleDelete}
        title="Delete conversation"
        description={`Are you sure you want to delete "${deleteTarget?.title}"? This action cannot be undone.`}
        confirmLabel="Delete"
        destructive
        loading={deleting}
      />
    </div>
  );
}
