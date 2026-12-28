ARG BASE=nginxinc/nginx-unprivileged:1.29-alpine
FROM ${BASE}
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY dist /usr/share/nginx/html
