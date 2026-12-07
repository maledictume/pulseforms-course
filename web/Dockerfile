FROM node:24-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
RUN npm run build
FROM nginx:1.28-alpine
ENV PF_API_HOST=api PF_REALTIME_HOST=realtime
COPY nginx.conf /etc/nginx/templates/default.conf.template
COPY resolver.envsh /docker-entrypoint.d/15-pulseforms-resolver.envsh
RUN chmod 755 /docker-entrypoint.d/15-pulseforms-resolver.envsh
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
