import ChatWorkspace from "@/components/chat/ChatWorkspace";

export default async function ConversationDetailPage({ params }) {
  const { id } = await params;
  return <ChatWorkspace conversationId={id} />;
}
