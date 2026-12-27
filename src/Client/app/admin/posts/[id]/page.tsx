"use client";

import { useParams } from "next/navigation";
import { PostEditorWorkspace } from "@/components/admin/posts/PostEditorWorkspace";

export default function AdminEditPostPage() {
  const params = useParams<{ id: string }>();
  const postId =
    typeof params?.id === "string"
      ? params.id
      : Array.isArray(params?.id)
        ? params.id[0]
        : "";

  return <PostEditorWorkspace mode="edit" postId={postId} />;
}
