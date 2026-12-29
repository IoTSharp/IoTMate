FROM node:24-alpine AS build

WORKDIR /app
COPY package.json pnpm-lock.yaml* pnpm-workspace.yaml ./
RUN corepack enable && pnpm config set minimum-release-age 0 && pnpm install --frozen-lockfile
COPY . .
ARG IOTMATE_BUILD_COMMIT
ARG IOTMATE_RELEASE
ARG IOTMATE_BUILD_TIME
RUN pnpm run build

FROM caddy:2-alpine

COPY Caddyfile /etc/caddy/Caddyfile
COPY --from=build /app/dist /srv

EXPOSE 8080
