# Frontend Kineline : build Angular puis service statique par nginx, qui relaie /api vers l'API.
FROM node:24-alpine AS build
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY . ./
# Configuration « docker » : l'API est appelée sur /api (même origine, relayée par nginx).
RUN npx ng build --configuration docker

FROM nginx:1.27-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist/kineline-web/browser /usr/share/nginx/html
EXPOSE 80
