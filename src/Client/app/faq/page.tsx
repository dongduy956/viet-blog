import type { Metadata } from "next";
import { HelpCenter } from "./HelpCenter";

export const metadata: Metadata = {
    title: "Câu hỏi thường gặp | VietBlog",
    description: "Giải đáp nhanh về tài khoản, bài viết và các tính năng đọc tin.",
};

export default function FaqPage() {
    return <HelpCenter />;
}
