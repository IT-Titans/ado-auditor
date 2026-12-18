FROM node:22-alpine AS build
WORKDIR /app

RUN corepack enable

# The manifest, the lockfile and the pnpm settings come first, so that the install layer
# is only rebuilt when one of them changes
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml .npmrc ./

# --frozen-lockfile fails the build when the lockfile does not match the manifest, instead
# of resolving versions that neither the lockfile nor CI has seen
RUN pnpm install --frozen-lockfile

# Copy the entire project
COPY . ./

# Tests deliberately do not run here. A failing RUN surfaces as a Docker build error
# with no test report and no coverage attached to the build. The pipeline runs them in
# its own Test stage instead, where the results and the coverage are published.

# The install above ran `nuxt prepare` as its postinstall step before the sources were
# copied, so the types and path aliases in .nuxt describe an empty project. Nuxt 4 builds
# in a directory of its own and leaves .nuxt as it is, while the Vue compiler reads the
# aliases from there to resolve imported prop types. Without this step the build fails
# with "Failed to resolve import source".
RUN pnpm nuxt prepare

# Build the project
RUN pnpm nuxt build --no-cache

# The image that runs: the Node runtime and the built server, nothing of the build
FROM node:22-alpine
WORKDIR /app

# Only the .output folder is needed from the build stage. It belongs to the unprivileged
# user the server runs as.
COPY --from=build --chown=node:node /app/.output/ ./

# The server keeps listening on port 80, which is where Azure App Service expects it.
# An unprivileged user may bind to a port below 1024 only if the container runtime
# allows it. Docker has done so by default since 20.10
# (net.ipv4.ip_unprivileged_port_start=0).
ENV PORT=80
ENV HOST=0.0.0.0

EXPOSE 80

# node is the unprivileged user (uid 1000) that the base image brings along. Without this
# line the server would run as root.
USER node

CMD ["node", "/app/server/index.mjs"]
