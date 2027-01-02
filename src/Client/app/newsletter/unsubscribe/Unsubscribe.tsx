"use client";

import { LinkActionPage } from "@/components/public/LinkActionPage";
import { openNewsletterLink } from "@/services/notificationService";

export function Unsubscribe() {
  return (
    <LinkActionPage
      title={["Ngừng nhận bản tin?", "Unsubscribe from the newsletter?"]}
      intro={["Bạn sẽ không nhận bản tin qua email nữa. Tài khoản của bạn, nếu có, không thay đổi.", "You will not receive the newsletter any more. Your account, if you have one, does not change."]}
      button={["Ngừng nhận bản tin", "Unsubscribe"]}
      doneTitle={["Đã ngừng gửi bản tin", "You are unsubscribed"]}
      done={["Chúng tôi sẽ không gửi bản tin tới địa chỉ này nữa. Bạn có thể đăng ký lại bất cứ lúc nào.", "No more newsletters go to this address. You can subscribe again at any time."]}
      failed={["Liên kết không hợp lệ. Hãy dùng liên kết trong bản tin gần nhất.", "The link is invalid. Use the link in the latest newsletter."]}
      next={{ href: "/", label: ["Về trang chủ", "Go to the home page"] }}
      run={token => openNewsletterLink("unsubscribe", token)}
    />
  );
}
