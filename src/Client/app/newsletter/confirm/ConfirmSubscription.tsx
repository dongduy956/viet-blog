"use client";

import { LinkActionPage } from "@/components/public/LinkActionPage";
import { openNewsletterLink } from "@/services/notificationService";

export function ConfirmSubscription() {
  return (
    <LinkActionPage
      title={["Xác nhận nhận bản tin", "Confirm your subscription"]}
      intro={["Bấm nút bên dưới để bắt đầu nhận bản tin qua email.", "Press the button to start receiving the newsletter."]}
      button={["Xác nhận đăng ký", "Confirm subscription"]}
      doneTitle={["Đã đăng ký nhận bản tin", "You are subscribed"]}
      done={["Bản tin tiếp theo sẽ được gửi tới email của bạn. Mỗi email đều có liên kết để ngừng nhận.", "The next newsletter goes to your inbox. Every mail has a link to unsubscribe."]}
      failed={["Liên kết không hợp lệ hoặc đã hết hạn. Hãy đăng ký lại để nhận liên kết mới.", "The link is invalid or has expired. Subscribe again to get a new one."]}
      next={{ href: "/posts", label: ["Đọc bài viết", "Read the posts"] }}
      run={token => openNewsletterLink("confirm", token)}
    />
  );
}
