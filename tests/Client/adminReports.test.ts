import { describe, expect, test } from "bun:test";
import {
  attentionItems,
  broadcastsVerdict,
  changeText,
  commentsVerdict,
  fileTypeName,
  formatBytes,
  mediaVerdict,
  membersVerdict,
  postsVerdict,
  systemVerdict,
} from "../../src/Client/libs/adminReports";

// The Gateway leaves out zeros and empty lists, so the tests pass only what it would send.
const data = (value: object) => value as never;
const views = (now: number, before?: number) =>
  data({ activity: [{ date: "2026-12-31", viewCount: now }], previousTotals: before ? { viewCount: before } : {} });

describe("comparison with the period before", () => {
  test("uses a percentage only when it is readable", () => {
    expect(changeText(120, 100, 30, "vi")).toBe("Tăng 20% so với 30 ngày trước đó");
    expect(changeText(70, 100, 7, "en")).toBe("Down 30% from the previous 7 days");
    expect(changeText(100, 100, 30, "vi")).toBe("Bằng 30 ngày trước đó");
    expect(changeText(0, 0, 30, "en")).toBe("Same as the previous 30 days");
  });

  test("gives a plain count when the earlier period was empty or small", () => {
    expect(changeText(5, 0, 30, "vi")).toBe("Tăng 5 so với 30 ngày trước đó");
    expect(changeText(13, 1, 30, "vi")).toBe("Tăng 12 so với 30 ngày trước đó");
    expect(changeText(3020, 20, 30, "vi")).toBe("Tăng 3.000 so với 30 ngày trước đó");
    expect(changeText(1001, 1000, 30, "vi")).toBe("Tăng 1 so với 30 ngày trước đó");
  });
});

describe("one sentence per report", () => {
  test("posts warn only about a clear drop in views", () => {
    expect(postsVerdict(views(70, 100), 30, "vi")).toEqual({
      tone: "warning", text: "Lượt xem đang giảm: còn 70 lượt, giảm 30% so với 30 ngày trước đó.",
    });
    expect(postsVerdict(views(85, 100), 30, "vi").tone).toBe("good");
    expect(postsVerdict(views(1, 19), 30, "vi").tone).toBe("good");
    expect(postsVerdict(data({}), 30, "vi").tone).toBe("info");
  });

  test("comments warn only when some waited over a day", () => {
    expect(commentsVerdict(data({ pendingComments: 9, pendingOver24Hours: 2 }), "vi")).toEqual({
      tone: "warning", text: "Có 2 bình luận chờ duyệt quá 24 giờ.",
    });
    expect(commentsVerdict(data({ pendingComments: 9 }), "vi").tone).toBe("good");
    expect(commentsVerdict(data({}), "vi").text).toBe("Không còn bình luận nào chờ duyệt.");
  });

  test("members and media describe the period", () => {
    expect(membersVerdict(data({ newUsersInPeriod: 8, previousNewUsers: 5 }), 30, "vi")).toEqual({
      tone: "good", text: "Có 8 thành viên mới trong 30 ngày qua, tăng 3 so với 30 ngày trước đó.",
    });
    expect(membersVerdict(data({ previousNewUsers: 40 }), 30, "vi").tone).toBe("warning");
    expect(membersVerdict(data({}), 30, "vi").tone).toBe("info");
    expect(mediaVerdict(data({ totalFiles: 2, totalBytes: 1536 }), 30, "vi").text)
      .toBe("Thư viện đang chiếm 1,5 KB, tăng thêm 0 B trong 30 ngày qua.");
    expect(mediaVerdict(data({}), 30, "vi").tone).toBe("info");
    expect(formatBytes(undefined, "vi")).toBe("0 B");
    expect(["image/svg+xml", "application/pdf", "text/plain"].map(type => fileTypeName(type, "vi"))).toEqual(["Ảnh SVG", "PDF", "text/plain"]);
  });

  test("broadcasts put failures before subscriber numbers", () => {
    const shrinking = data({
      activeAudience: 10, newsletterSubscribersInPeriod: 1,
      activity: [{ date: "2026-12-31", telegramUnsubscriptions: 3 }],
    });
    expect(broadcastsVerdict(shrinking, data({ failedBroadcasts: 1, failedRecipients: 4 }), 30, "vi").tone).toBe("bad");
    expect(broadcastsVerdict(shrinking, data({ failedRecipients: 4 }), 30, "vi").text)
      .toBe("Có 4 lượt gửi tin không được tiếp nhận.");
    expect(broadcastsVerdict(shrinking, data({}), 30, "vi").text)
      .toBe("Số ngừng nhận tin (3) nhiều hơn số đăng ký mới (1) trong 30 ngày qua.");
    expect(broadcastsVerdict(data({ activeAudience: 10 }), data({}), 30, "vi").tone).toBe("good");
    expect(broadcastsVerdict(data({}), data({}), 30, "vi").tone).toBe("info");
  });

  test("system names the services that stopped and never guesses", () => {
    const running = data({ services: [{ service: "Auth", status: "healthy" }, { service: "Jobs", status: "healthy" }] });
    const stopped = data({ services: [{ service: "Auth", status: "healthy" }, { service: "Jobs", status: "unreachable" }] });
    expect(systemVerdict(stopped, undefined, "vi")).toEqual({ tone: "bad", text: "Dịch vụ không hoạt động: Tác vụ nền." });
    expect(systemVerdict(running, data({ failed: 2 }), "vi")?.tone).toBe("warning");
    expect(systemVerdict(running, data({}), "vi")?.tone).toBe("good");
    expect(systemVerdict(running, undefined, "vi")).toBeUndefined();
    expect(systemVerdict(undefined, data({}), "vi")).toBeUndefined();
    expect(systemVerdict(data({}), data({}), "vi")).toBeUndefined();
  });
});

describe("things to act on", () => {
  test("lists the most serious first, each with a place to go", () => {
    const items = attentionItems({
      content: data({ pendingOver24Hours: 3 }),
      broadcasts: data({ failedBroadcasts: 1 }),
      health: data({ services: [{ service: "Media", status: "unhealthy" }] }),
      transfers: data({ failed: 2 }),
    }, "vi");
    expect(items.map(item => [item.key, item.tone, item.href])).toEqual([
      ["services", "bad", "/admin/reports/system"],
      ["broadcasts", "bad", "/admin/broadcasts"],
      ["comments", "warning", "/admin/comments"],
      ["transfers", "warning", "/admin/reports/system"],
    ]);
  });

  test("is empty when nothing is wrong or nothing is readable", () => {
    expect(attentionItems({}, "vi")).toEqual([]);
    expect(attentionItems({
      content: data({ pendingComments: 4 }), broadcasts: data({}), transfers: data({}),
      health: data({ services: [{ service: "Media", status: "healthy" }] }),
    }, "en")).toEqual([]);
  });
});
