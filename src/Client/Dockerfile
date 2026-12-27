FROM oven/bun:1.2.21-alpine AS dependencies
WORKDIR /app

COPY src/Client/package.json src/Client/bun.lock ./
RUN bun install --frozen-lockfile

FROM dependencies AS build
ARG GATEWAY_URL=http://gateway:5000
ARG NOTIFICATION_HTTP_URL=http://notification-service:5104
ARG NEXT_PUBLIC_JOBS_REALTIME_URL
ENV GATEWAY_URL=$GATEWAY_URL
ENV JOBS_REALTIME_URL=$NEXT_PUBLIC_JOBS_REALTIME_URL
ENV NEXT_PUBLIC_JOBS_REALTIME_URL=$NEXT_PUBLIC_JOBS_REALTIME_URL
ENV NEXT_TELEMETRY_DISABLED=1

COPY src/Client/ ./
RUN test -n "$NEXT_PUBLIC_JOBS_REALTIME_URL" && bun run build

FROM node:22-alpine AS runtime
WORKDIR /app

ENV NODE_ENV=production
ENV NEXT_TELEMETRY_DISABLED=1
ENV HOSTNAME=0.0.0.0
ENV PORT=3000

COPY --from=build --chown=node:node /app/public ./public
COPY --from=build --chown=node:node /app/.next/standalone ./
COPY --from=build --chown=node:node /app/.next/static ./.next/static

USER node
EXPOSE 3000
CMD ["node", "server.js"]

