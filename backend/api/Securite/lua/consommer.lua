-- Consomme un refresh token et émet le suivant, de façon atomique : une révocation ne peut pas
-- s'intercaler. Un rejeu (vol probable) révoque toute la famille.
-- KEYS[1] = sae:rt:<id>   KEYS[2] = sae:rtused:<id>   KEYS[3] = sae:rt:<nouvel id>
-- ARGV[1] = empreinte présentée   ARGV[2] = durée de vie (s)
-- ARGV[3] = nouvel id   ARGV[4] = nouvelle empreinte   ARGV[5] = préfixe des jetons ("sae:rt:")
local v = redis.call('HMGET', KEYS[1], 'uid', 'fam', 'h')
if not v[1] then
  -- Jeton absent : déjà utilisé (rejeu) ou inconnu/expiré
  local fam = redis.call('GET', KEYS[2])
  if not fam then return {'inconnu'} end
  for _, id in ipairs(redis.call('SMEMBERS', 'sae:rtfam:' .. fam)) do redis.call('DEL', ARGV[5] .. id) end
  redis.call('DEL', 'sae:rtfam:' .. fam)
  return {'rejeu'}
end
if v[3] ~= ARGV[1] then return {'invalide'} end

local ttl = tonumber(ARGV[2])
redis.call('DEL', KEYS[1])
redis.call('SET', KEYS[2], v[2], 'EX', ttl)
redis.call('HSET', KEYS[3], 'uid', v[1], 'fam', v[2], 'h', ARGV[4])
redis.call('EXPIRE', KEYS[3], ttl)
for cle, membre in pairs({['sae:rtfam:' .. v[2]] = ARGV[3], ['sae:rtuser:' .. v[1]] = v[2]}) do
  redis.call('SADD', cle, membre)
  redis.call('EXPIRE', cle, ttl)
end
return {'ok', v[1]}
