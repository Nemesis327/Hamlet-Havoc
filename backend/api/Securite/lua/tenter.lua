-- Compte une tentative de connexion AVANT la vérification du mot de passe, de façon atomique :
-- des essais simultanés ne peuvent pas tous passer, et le compteur expire toujours.
-- KEYS[1] = sae:loginfail:<clé>   ARGV[1] = durée du blocage (s)   ARGV[2] = échecs avant blocage
local n = redis.call('INCR', KEYS[1])
local ttl = redis.call('TTL', KEYS[1])
-- Le blocage dure toute la durée à partir du dernier essai permis, sans être prolongé ensuite
if ttl < 0 or n == tonumber(ARGV[2]) then
  ttl = tonumber(ARGV[1])
  redis.call('EXPIRE', KEYS[1], ttl)
end
return {n, ttl}
