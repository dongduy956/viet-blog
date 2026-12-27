import type { Metadata } from "next";
import { InformationPage } from "@/components/public/InformationPage";

export const metadata: Metadata = {
    title: "Điều khoản sử dụng | VietBlog",
    description: "Các nguyên tắc sử dụng nền tảng và nội dung dành cho thành viên.",
};

export default function TermsPage() {
    return (
        <InformationPage
            eyebrow="Điều khoản"
            title="Điều khoản sử dụng"
            intro="Khi sử dụng {siteName}, bạn đồng ý tuân thủ các nguyên tắc dưới đây nhằm duy trì một không gian đọc và chia sẻ an toàn, tôn trọng và hữu ích."
            updatedAt="02/10/2026"
            sections={[
                {
                    title: "Tài khoản",
                    items: [
                        "Cung cấp thông tin chính xác và bảo mật thông tin đăng nhập của bạn.",
                        "Không sử dụng tài khoản để mạo danh, gây hiểu nhầm hoặc làm ảnh hưởng đến trải nghiệm của người khác.",
                        "Thông báo ngay cho đội ngũ hỗ trợ nếu nghi ngờ tài khoản bị truy cập trái phép.",
                    ],
                },
                {
                    title: "Nội dung và bình luận",
                    paragraphs: ["Bạn chịu trách nhiệm với nội dung mình đăng tải. Không gửi bình luận vi phạm pháp luật, xúc phạm, quấy rối hoặc spam. {siteName} có quyền ẩn hoặc gỡ nội dung vi phạm nhằm bảo vệ cộng đồng."],
                },
                {
                    title: "Quyền đối với nội dung",
                    paragraphs: ["Tác giả giữ quyền đối với bài viết do mình tạo. Việc đọc bài viết không mặc nhiên cho phép sao chép hoặc tái xuất bản khi chưa có sự đồng ý của tác giả."],
                },
                {
                    title: "Tính liên tục của dịch vụ",
                    paragraphs: ["{siteName} có thể cập nhật hoặc tạm bảo trì một số tính năng để cải thiện trải nghiệm đọc. Các bài viết mang tính chia sẻ góc nhìn và thông tin tham khảo."],
                },
                {
                    title: "Liên hệ",
                    paragraphs: ["Mọi câu hỏi về điều khoản hoặc phản hồi nội dung xin gửi về {contactEmail}."],
                },
            ]}
            en={{
                eyebrow: "Terms",
                title: "Terms of Service",
                intro: "By using {siteName}, you agree to these guidelines so our reading community stays respectful, safe, and helpful.",
                updatedAt: "02/10/2026",
                sections: [
                    {
                        title: "Your account",
                        items: [
                            "Provide accurate account details and keep your password secure.",
                            "Do not impersonate others or disrupt community discussions.",
                            "Let our support team know if you suspect unauthorized access to your account.",
                        ],
                    },
                    {
                        title: "Content and comments",
                        paragraphs: ["You are responsible for what you post. Do not publish illegal, abusive, harassing, or spam content. {siteName} may hide or remove content that violates these guidelines."],
                    },
                    {
                        title: "Content ownership",
                        paragraphs: ["Authors retain rights to their writing. Reading articles does not grant permission to copy or republish them without consent."],
                    },
                    {
                        title: "Service availability",
                        paragraphs: ["{siteName} may update features or run scheduled maintenance to keep improving your reading experience."],
                    },
                    {
                        title: "Contact",
                        paragraphs: ["Questions about these terms or published content can be sent to {contactEmail}."],
                    },
                ],
            }}
        />
    );
}
