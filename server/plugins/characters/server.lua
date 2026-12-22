-- CharacterCreation: a ReVIvedMP server plugin.
-- /newcharacter opens the character creator in a player's game. What they make is kept in the server's
-- database and put back on every later join. Nothing opens by itself on a first join (owner, 2026-12-12).
--
-- Messages (docs/plugins.md):
--   server -> game  "creator:open"     data: "name=<suggested name>"
--   game -> server  "creator:done"     data: "name=<name>;model=<own|hex>;outfit=<hex>"
--   server -> game  "character:apply"  data: "model=<own|hex>;outfit=<hex>"

db.exec([[CREATE TABLE IF NOT EXISTS characters (
  player  TEXT PRIMARY KEY,   -- the player's name on this server, lower case
  name    TEXT NOT NULL,      -- the character's name, shown on the name tag
  model   TEXT NOT NULL,      -- "own" (the character of the player's save) or a model hash in hex
  outfit  TEXT NOT NULL,      -- an outfit hash in hex, "0" for none
  created INTEGER NOT NULL
)]])

local function key(player) return string.lower(player.name) end

-- "a=1;b=2" -> { a = "1", b = "2" }
local function fields(data)
  local t = {}
  for k, v in string.gmatch(data or "", "([%w_]+)=([^;]*)") do t[k] = v end
  return t
end

local function hex(s, max_len)
  return type(s) == "string" and #s >= 1 and #s <= max_len and not string.find(s, "[^0-9a-fA-F]")
end

-- A name is 2 to 24 letters, spaces, apostrophes and dashes; each word starts with a capital.
local function clean_name(s)
  s = string.gsub(s or "", "^%s+", "")
  s = string.gsub(s, "%s+$", "")
  s = string.gsub(s, "%s+", " ")
  if #s < 2 or #s > 24 or string.find(s, "[^%a '%-]") then return nil end
  return (string.gsub(s, "(%a)([%a'%-]*)", function(a, rest) return string.upper(a) .. string.lower(rest) end))
end

local function open_creator(player)
  if not player.scripts then
    chat(player.id, "This server has a character creator; update ReVIvedMP to 0.0.124 or newer to use it.")
    return
  end
  emitNet(player.id, "creator:open", "name=")
end

on("playerJoined", function(player)
  local row = db.query("SELECT name, model, outfit FROM characters WHERE player = ?", key(player))[1]
  if row then
    if row.name ~= "" then setCharacter(player.id, row.name) end
    emitNet(player.id, "character:apply", "model=" .. row.model .. ";outfit=" .. row.outfit)
  end
end)

onNet("creator:done", function(player, data)
  local f = fields(data)
  local model_ok = f.model == "own" or hex(f.model, 16)
  if not model_ok or not hex(f.outfit or "", 8) then
    chat(player.id, "That character wasn't saved. Try again.")
    open_creator(player)
    return
  end
  -- The character's name is the one picked in the launcher (shown on the name tag); a name sent here is optional.
  local name = clean_name(f.name) or ""
  db.exec("INSERT INTO characters (player, name, model, outfit, created) VALUES (?, ?, ?, ?, ?) " ..
          "ON CONFLICT(player) DO UPDATE SET name = excluded.name, model = excluded.model, outfit = excluded.outfit",
          key(player), name, string.lower(f.model), string.lower(f.outfit), now())
  if name ~= "" then setCharacter(player.id, name) end
  chat(player.id, "Your character is saved on this server. /newcharacter starts over.")
  log(player.name .. " saved a character")
end)

on("command", function(player, command)
  if command == "newcharacter" then open_creator(player) end
end)
