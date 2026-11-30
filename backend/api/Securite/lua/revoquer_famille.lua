-- Révoque toute une famille de refresh tokens (déconnexion ou rejeu détecté).
-- KEYS[1] = sae:rtfam:<famille>   ARGV[1] = préfixe des jetons ("sae:rt:")
local ids = redis.call('SMEMBERS', KEYS[1])
for _, id in ipairs(ids) do redis.call('DEL', ARGV[1] .. id) end
redis.call('DEL', KEYS[1])
return #ids
