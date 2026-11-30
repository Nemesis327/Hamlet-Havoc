-- Consomme un refresh token (rotation), de façon atomique.
-- KEYS[1] = sae:rt:<id>      KEYS[2] = sae:rtused:<id>
-- ARGV[1] = empreinte SHA-256 du secret présenté   ARGV[2] = durée de vie du marqueur (s)
local v = redis.call('HMGET', KEYS[1], 'uid', 'fam', 'h')
if not v[1] then
  -- Jeton absent : déjà utilisé (rejeu => vol probable) ou inconnu/expiré
  local fam = redis.call('GET', KEYS[2])
  if fam then return {'rejeu', fam} end
  return {'inconnu'}
end
if v[3] ~= ARGV[1] then return {'invalide'} end
redis.call('DEL', KEYS[1])
redis.call('SET', KEYS[2], v[2], 'EX', tonumber(ARGV[2]))
return {'ok', v[1], v[2]}
