-- voice: proximity voice chat for ReVIvedMP (B150). Needs ReVIvedMP 0.1.88 or newer and voice = true in
-- revived-server.toml (the server then hosts a Mumble-protocol voice server on TCP, on the game's port number).
--
-- Players join voice by themselves when they join the server (0.1.95).
--   /voice off    leave voice (remembered for you while the server runs, also when you rejoin)
--   /voice on     join again
--   /voice        your voice state
--
-- Players hear each other within the server's voice_range (20 m unless the config says otherwise); the server
-- enforces it. How the microphone opens (push to talk, toggle or voice activation) and the key (F3 unless changed)
-- are each player's own, in the launcher's Settings > You. Messages from the game (docs: Lua API > Game messages):
-- "voice:status" with state=connected|failed|closed|nomic and why=<text>.

local off = {}   -- lower-case player name -> true: they turned voice off

local function key(player) return string.lower(player.name) end

local function short(text)
  text = string.gsub(text or "", "[%c]", " ")
  if #text > 120 then text = string.sub(text, 1, 117) .. "..." end
  return text
end

on("playerJoined", function(player)
  if not voiceEnabled() or not player.scripts then return end
  if off[key(player)] then
    chat(player.id, "This server has proximity voice (off for you): /voice on to join.")
    return
  end
  voiceConnect(player.id)
end)

on("command", function(player, command, args)
  if command ~= "voice" then return end
  local what = string.lower(args or "")
  if not voiceEnabled() then
    chat(player.id, "Voice isn't on for this server.")
    return
  end
  if what == "on" then
    if not player.scripts then
      chat(player.id, "Update ReVIvedMP to use voice on this server.")
      return
    end
    off[key(player)] = nil
    voiceConnect(player.id)
    chat(player.id, "Connecting voice...")
  elseif what == "off" then
    off[key(player)] = true
    voiceDisconnect(player.id)
    chat(player.id, "Voice off. /voice on to join again.")
  else
    chat(player.id, ("Voice %s. Use /voice on or /voice off."):format(voiceConnected(player.id) and "on" or "off"))
  end
end)

onNet("voice:status", function(player, data)
  local state = string.match(data, "state=([%w_]+)")
  local why = short(string.match(data, "why=([^;]*)"))
  if state == "nomic" then
    chat(player.id, "Voice is on, but no microphone was found: you can listen, not talk.")
  elseif state == "failed" then
    chat(player.id, "Voice couldn't connect: " .. why)
    log(player.name .. ": voice failed: " .. why)
  elseif state == "closed" and why ~= "" then
    chat(player.id, "Voice disconnected: " .. why)
  end
end)
