# Node 24.23.0, npm 11.21.3; official image, reviewed before use.
FROM node:24.23.0-bookworm-slim@sha256:f3690d9da7fcdea20facb2f14f08cbd0f6e442164d8b4bae44f11e850597b48f AS build
WORKDIR /source
COPY apps/web/package.json apps/web/package-lock.json apps/web/.npmrc ./
RUN npm ci --ignore-scripts --no-audit --no-fund
COPY apps/web/index.html apps/web/vite.config.ts apps/web/tsconfig.json ./
COPY apps/web/src/ src/
RUN npm run build

FROM node:24.23.0-bookworm-slim@sha256:f3690d9da7fcdea20facb2f14f08cbd0f6e442164d8b4bae44f11e850597b48f
WORKDIR /app
COPY --from=build --chown=node:node /source/dist/ ./dist/
COPY --chown=node:node apps/web/server.mjs ./server.mjs
ENV NODE_ENV=production
USER node
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=5s --retries=6 CMD ["node", "--input-type=module", "-e", "fetch('http://127.0.0.1:8080/health/live').then(r=>process.exit(r.ok?0:1)).catch(()=>process.exit(1))"]
CMD ["node", "server.mjs"]
