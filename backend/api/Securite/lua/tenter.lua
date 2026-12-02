-- Compte une tentative de connexion AVANT la vérification du mot de passe, de façon atomique :
-- des essais simultanés ne peuvent pas tous passer, et le compteur expire toujours.
-- KEYS[1] = sae:loginfail:<clé>   ARGV[1] = durée du blocage (s)
local n = redis.call('INCR', KEYS[1])
local ttl = redis.call('TTL', KEYS[1])
if ttl < 0 then
  ttl = tonumber(ARGV[1])
  redis.call('EXPIRE', KEYS[1], ttl)
end
return {n, ttl}
