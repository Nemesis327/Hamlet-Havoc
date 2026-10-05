# Reverse proxy : point d'entrée unique (HTTPS) vers l'API et le matchmaking
FROM nginx:stable-alpine

# On remplace la configuration par défaut par la nôtre
RUN rm /etc/nginx/conf.d/default.conf
COPY nginx.conf /etc/nginx/conf.d/sae.conf

# Les certificats ne sont PAS copiés dans l'image :
# ils sont montés en volume dans /etc/nginx/certs (voir docker-compose)

EXPOSE 80 443

HEALTHCHECK --interval=30s --timeout=3s --retries=3 \
  CMD wget -q --spider http://127.0.0.1/health || exit 1
