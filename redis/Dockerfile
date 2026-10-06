# Redis : stockage des files d'attente du matchmaking
FROM redis:7-alpine

COPY redis.conf /usr/local/etc/redis/redis.conf

# Exécution sans privilèges root
USER redis

# Port interne uniquement : ne PAS le publier dans docker-compose
EXPOSE 6379

HEALTHCHECK --interval=10s --timeout=3s --retries=5 \
  CMD REDISCLI_AUTH="$REDIS_PASSWORD" redis-cli ping | grep -q PONG || exit 1

# Le mot de passe vient de la variable d'environnement REDIS_PASSWORD (.env),
# il n'est donc jamais écrit dans l'image
CMD ["sh", "-c", "exec redis-server /usr/local/etc/redis/redis.conf --requirepass \"$REDIS_PASSWORD\""]
