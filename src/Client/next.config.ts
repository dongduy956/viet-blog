import type { NextConfig } from "next";

const gatewayUrl = process.env.GATEWAY_URL || "http://localhost:5000";
const notificationUrl = process.env.NOTIFICATION_HTTP_URL || "http://localhost:5104";
const jobsRealtimeUrl =
    process.env.JOBS_REALTIME_URL ?? "http://localhost:5006";

const nextConfig: NextConfig = {
    output: "standalone",
    images: {
        // Each width is a separate conversion that uses CDN quota. See libs/cdnImage.ts.
        imageSizes: [96, 192, 384],
        deviceSizes: [640, 1080, 1600],
        remotePatterns: [
            {
                protocol: "https",
                hostname: "images.unsplash.com",
            },
        ],
    },
    experimental: {
        proxyTimeout: 40 * 60 * 1000,
        proxyClientMaxBodySize: "32mb",
    },
    env: {
        NEXT_PUBLIC_GATEWAY_URL:
            process.env.NEXT_PUBLIC_GATEWAY_URL ?? gatewayUrl,
        NEXT_PUBLIC_JOBS_REALTIME_URL:
            process.env.NEXT_PUBLIC_JOBS_REALTIME_URL ?? jobsRealtimeUrl,
    },
    async rewrites() {
        return [
            {
                source: "/b/:path*",
                destination: `${notificationUrl}/b/:path*`,
            },
            {
                source: "/api/:path*",
                destination: `${gatewayUrl}/api/:path*`,
            },
        ];
    },
};

export default nextConfig;

