import type { Metadata } from "next";
import { InformationPage } from "@/components/public/InformationPage";

export const metadata: Metadata = {
    title: "Chính sách bảo mật | VietBlog",
    description: "Thông tin về cách thu thập, sử dụng và bảo vệ dữ liệu bạn đọc.",
};

export default function PrivacyPage() {
    return (
        <InformationPage
            eyebrow="Quyền riêng tư"
            title="Chính sách bảo mật"
            intro="Chính sách này mô tả các nhóm dữ liệu {siteName} xử lý để phục vụ bạn đọc và các lựa chọn của bạn đối với dữ liệu cá nhân."
            updatedAt="02/10/2026"
            sections={[
                {
                    title: "Dữ liệu được xử lý",
                    items: [
                        "Thông tin tài khoản bạn cung cấp, như tên hiển thị, tên đăng nhập và email.",
                        "Nội dung và thao tác bạn chủ động thực hiện, gồm bình luận, bài đã lưu, lịch sử đọc và tác giả theo dõi.",
                        "Địa chỉ email đăng ký bản tin và thời điểm đăng ký.",
                        "Thông tin cần thiết để giữ an toàn phiên đăng nhập và hạn chế truy cập bất thường.",
                    ],
                },
                {
                    title: "Mục đích sử dụng",
                    paragraphs: ["{siteName} sử dụng dữ liệu để xác thực tài khoản, cá nhân hóa trải nghiệm đọc, gửi bản tin bạn đăng ký và hỗ trợ kịp thời khi bạn cần."],
                },
                {
                    title: "Lưu trữ và bảo vệ",
                    paragraphs: ["Dữ liệu chỉ được truy cập theo phân quyền phù hợp và lưu trữ trong thời gian cần thiết để phục vụ tài khoản hoặc hỗ trợ người dùng."],
                },
                {
                    title: "Lựa chọn của bạn",
                    items: [
                        "Cập nhật thông tin hồ sơ trong trang cá nhân bất cứ lúc nào.",
                        "Bỏ lưu bài viết hoặc ngừng theo dõi tác giả dễ dàng.",
                        "Gửi yêu cầu hỗ trợ xem, sửa hoặc xóa dữ liệu qua {contactEmail}.",
                    ],
                },
                {
                    title: "Liên hệ bảo mật",
                    paragraphs: ["Nếu phát hiện vấn đề liên quan đến an toàn tài khoản hoặc quyền riêng tư, hãy liên hệ {securityEmail}."],
                },
            ]}
            en={{
                eyebrow: "Privacy",
                title: "Privacy Policy",
                intro: "This policy explains what information {siteName} collects to provide your reading experience and the choices available to you.",
                updatedAt: "02/10/2026",
                sections: [
                    {
                        title: "Information we collect",
                        items: [
                            "Account details you provide, such as display name, username, and email address.",
                            "Actions you take on the site, including comments, saved articles, reading history, and followed authors.",
                            "Email addresses submitted for newsletter updates.",
                            "Essential session security details to protect your account against unauthorized access.",
                        ],
                    },
                    {
                        title: "How we use information",
                        paragraphs: ["{siteName} uses your information to keep you signed in, personalize reading suggestions, deliver updates you requested, and support your account."],
                    },
                    {
                        title: "Storage & protection",
                        paragraphs: ["Access to data is limited to authorized roles and retained only as long as needed to serve your account and reader features."],
                    },
                    {
                        title: "Your choices",
                        items: [
                            "Update your profile information anytime from your account page.",
                            "Unsave articles or unfollow authors whenever you wish.",
                            "Request help viewing, updating, or removing data via {contactEmail}.",
                        ],
                    },
                    {
                        title: "Security contact",
                        paragraphs: ["If you notice a privacy concern or security issue, please reach out to {securityEmail}."],
                    },
                ],
            }}
        />
    );
}
