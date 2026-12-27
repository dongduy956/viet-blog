import {expect, test} from "bun:test";
import { summarizeTracking } from "../../src/Client/services/broadcastTracking";
import config from "../../src/Client/next.config";

test("website routes public tracking URLs to the Notification HTTP host", async () => {
  const routes = await config.rewrites!();
  expect(routes).toContainEqual({
    source: "/b/:path*",
    destination: `${process.env.NOTIFICATION_HTTP_URL || "http://localhost:5104"}/b/:path*`,
  });
});

test("counts people separately from actions and uses only observed opens for CTOR", () => {
  const result = summarizeTracking([
    { position: 1, status: "sent", opens: 3, clicks: 2, replies: 1, rating: 5 },
    { position: 2, status: "sent", opens: 0, clicks: 1, replies: 0 },
    { position: 3, status: "sent", opens: 1, clicks: 0, replies: 0 },
    { position: 4, status: "failed", opens: 0, clicks: 0, replies: 0 },
  ]);
  expect(result).toMatchObject({
    sent: 3, failed: 1, opened: 2, clicked: 2, responded: 1,
    opens: 4, clicks: 3, replies: 1, engaged: 3,
    ctor: 50, averageRating: 5,
  });
});

test("empty or unsupported signals have no rate", () => {
  expect(summarizeTracking([])).toMatchObject({ ctor: null, averageRating: null, sent: 0 });
});
