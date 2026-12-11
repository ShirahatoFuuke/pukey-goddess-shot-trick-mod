--[[
  BacchusTweaks⁠​‌‌‌​​‌‌​‌‌​‌​​​​‌‌​‌​​‌​‌‌‌​​‌​​‌‌​​​​‌​‌‌​‌​​​​‌‌​​​​‌​‌‌‌​‌​​​‌‌​‌‌‌‌⁠ —— 酒鬼女神的酒诡 自定义插件（配合悬浮窗 BacchusOverlay.exe 使用）

  功能：
    1. 自动翻开三杯（开关）                         —— 当局有效
    2. 把某个位置的那杯换成指定种类 + 指定度数       —— 只影响这一杯、这一回合
    3. 给玩家加酒诡卡                               —— 当局有效，对局结束自动收回
    4. 加 / 减 / 设定硬币                             —— 永久
    5. 调整玩家 / 梵·醺儿的醉酒度和醉酒度上限       —— 玩家上限永久，其余当局有效
    6. 指定梵·醺儿喝哪一杯、让梵·醺儿这回合多喝一杯 —— 只生效一次

  控制台命令（F10）：
    bt_help
    bt_flip on|off                     自动翻开三杯
    bt_glass <位置1-3> <酒ID> <度数>    换杯（1=左 2=中 3=右）
    bt_drinks / bt_tricks              列出酒 / 酒诡卡
    bt_addtrick <卡ID> [数量]
    bt_coin <数量>                     加硬币（负数为减少）
    bt_setcoin <数量>                  把硬币设为指定数量
    bt_removetrick <第几张> [卡ID] | all  删除手上的酒诡卡
    bt_fampick 0|1|2|3                 梵·醺儿喝哪杯（0=不指定 1=左 2=中 3=右）
    bt_double none|enemy               梵·醺儿这回合多喝一杯
    bt_alc player|enemy <数值>          设置醉酒度
    bt_max player|enemy <数值>          设置醉酒度上限（player 永久）
  悬浮窗通过 cmd.txt 发命令，插件把状态写到 state.txt / lists.txt / result.txt。
]]

local MOD_DIR     = "ue4ss/Mods/BacchusTweaks/"
local CMD_FILE    = MOD_DIR .. "cmd.txt"
local CMD_WORK    = MOD_DIR .. "cmd.working"
local STATE_FILE  = MOD_DIR .. "state.txt"
local LISTS_FILE  = MOD_DIR .. "lists.txt"
local RESULT_FILE = MOD_DIR .. "result.txt"

local SETTINGS_FILE = MOD_DIR .. "settings.txt"

-- 开关存进 settings.txt（key=value 每行一个）：跨局、关掉游戏再开都保留
--   autoflip  自动翻杯 0/1
--   trickfree 酒诡卡无视醉酒度 0/1
--   trickrank 酒诡卡固定等级（0 = 原样，1~最高级，99 = MAX）
local Settings = { autoflip = "0", trickfree = "0", trickrank = "0" }

local function loadSettings()
    local f = io.open(SETTINGS_FILE, "r")
    if not f then return end
    for line in (f:read("*a") or ""):gmatch("[^\r\n]+") do
        local k, v = line:match("^(%w+)=(%S*)")
        if k then Settings[k] = v end
    end
    f:close()
end

local function saveSettings()
    local f = io.open(SETTINGS_FILE, "w")
    if not f then return end
    for _, k in ipairs({ "autoflip", "trickfree", "trickrank" }) do f:write(k .. "=" .. tostring(Settings[k]) .. "\n") end
    f:close()
end

local function saveAutoFlip(on) Settings.autoflip = on and "1" or "0"; saveSettings() end

loadSettings()
local AutoFlip   = Settings.autoflip == "1"
local TrickFree  = Settings.trickfree == "1"
local TrickRank  = tonumber(Settings.trickrank) or 0
local FlippedByMod = {}    -- 插件翻开的杯子：{ glass = 杯子, drink = 当时的酒数据地址 }
local AddedCards = {}      -- 插件加进手牌的卡（对象），对局结束时收回
local WasInMatch = false
local ResultSeq  = 0
local LastState  = ""
local FamPick    = 0       -- 梵·醺儿要喝的位置（0=不指定），生效一次后清零
local DoubleWho  = nil     -- "enemy"：梵·醺儿这回合多喝一杯，生效一次后清空
local Notices    = {}      -- 选杯时自动发生的事，随下一次结果提示发给悬浮窗
local LastSelSig = ""
local HookTried  = false

------------------------------------------------------------------ 工具函数
local function log(msg) print("[BacchusTweaks] " .. tostring(msg) .. "\n") end

local function valid(o)
    if o == nil then return false end
    local ok, r = pcall(function() return o:IsValid() end)
    return ok and r
end

local function ftext(t)
    local ok, s = pcall(function() return t:ToString() end)
    if ok and s then return s end
    return "?"
end

local function fullName(o)
    local ok, n = pcall(function() return o:GetFullName() end)
    if ok and n then return n end
    return ""
end

local function addr(o)
    local ok, a = pcall(function() return o:GetAddress() end)
    if ok then return a end
    return nil
end

local function progress()
    local p = FindFirstOf("BCS_PlayerProgressSubsystem")
    if valid(p) then return p end
end

local function mainGame()
    local m = FindFirstOf("BCS_MainGameSubsystem")
    if valid(m) then return m end
end

-- 是否在酒局里：主游戏控制器 + 牌桌 + 玩家 + 对手都在
local function inMatch()
    local m = mainGame()
    if not m or not valid(m.Player) or not valid(m.Bartender) or not valid(m.Board) then return false end
    local pc = FindFirstOf("PlayerController")
    if not valid(pc) then return false end
    return fullName(pc):find("MainGame", 1, true) ~= nil
end

local function arrayToTable(arr)
    local t = {}
    pcall(function() arr:ForEach(function(_, e) t[#t + 1] = e:get() end) end)
    return t
end

------------------------------------------------------------------ 酒 / 卡 资源表
-- 只取资源本体（/Game/...DA_xxx.DA_xxx），不含运行时复制品和 CDO
local function isPureAsset(o)
    local n = fullName(o)
    return n:find("/Game/", 1, true) ~= nil and n:find(":", 1, true) == nil and n:find("Default__", 1, true) == nil
end

local function drinkAssets()
    local map = {}
    for _, d in ipairs(FindAllOf("BCS_DrinkDataAsset") or {}) do
        if valid(d) and isPureAsset(d) and map[d.DrinkID] == nil then map[d.DrinkID] = d end
    end
    return map
end

local function trickAssets()
    local map = {}
    for _, s in ipairs(FindAllOf("BCS_SkillItemDataAsset") or {}) do
        if valid(s) and isPureAsset(s) and not fullName(s):find("FamSkill", 1, true) then
            if map[s.SkillItemID] == nil then map[s.SkillItemID] = s end
        end
    end
    local p = progress()
    if p then
        pcall(function()
            p.SkillItemCache:ForEach(function(k, v)
                local s = v:get()
                if valid(s) and map[k:get()] == nil then map[k:get()] = s end
            end)
        end)
    end
    return map
end

-- 梵诡（梵·醺儿的规则变更）：游戏里是 BCS_FamSkillItemDataAsset，
-- 资源名 DA_FamSkillItem_0001 ~ 0019。游戏只在用到时才加载，所以这里主动全部加载一次。
local FamLoadedDir = nil

local function tryLoad(path)
    local o = nil
    pcall(function() o = StaticFindObject(path) end)
    if valid(o) then return o end
    pcall(function() o = LoadAsset(path) end)
    if valid(o) then return o end
    return nil
end

local function famItemPath(dir, i)
    local n = string.format("DA_FamSkillItem_%04d", i)
    return dir .. n .. "." .. n
end

local FamCount = 0

local function famLoadAll()
    -- 已知文件夹：每次都按路径重新取（加载的资源没人引用时可能被回收）
    if FamLoadedDir then
        local list = {}
        for i = 1, FamCount do
            local o = tryLoad(famItemPath(FamLoadedDir, i))
            if o then list[#list + 1] = o end
        end
        return list
    end
    -- 候选文件夹：已加载的梵诡所在文件夹优先，其次按酒诡卡文件夹推测
    local dirs, seen = {}, {}
    local function add(d) if d and not seen[d] then seen[d] = true; dirs[#dirs + 1] = d end end
    for _, s in ipairs(FindAllOf("BCS_FamSkillItemDataAsset") or {}) do
        add(fullName(s):match("(/Game/%S-/)DA_FamSkillItem_%d+"))
    end
    for _, s in ipairs(FindAllOf("BCS_SkillItemDataAsset") or {}) do
        local d = fullName(s):match("(/Game/%S-/)[^/%s]+%.[^/%s]+$")
        if d then
            local parent = d:match("^(.*/)[^/]+/$")
            add(d .. "FamSkill/")   -- 实际位置：/Game/Bacchus/Gameplay/MainGame/SkillItem/FamSkill/
            add(d)
            if parent then add(parent .. "FamSkill/"); add(parent .. "FamSkillItem/"); add(parent .. "FamRule/") end
        end
    end
    for _, dir in ipairs(dirs) do
        if tryLoad(famItemPath(dir, 1)) or tryLoad(famItemPath(dir, 2)) then
            local list, miss = {}, 0
            for i = 1, 60 do
                local o = tryLoad(famItemPath(dir, i))
                if o then list[#list + 1] = o; miss = 0; FamCount = i else miss = miss + 1 end
                if i > 19 and miss >= 3 then break end
            end
            FamLoadedDir = dir
            log("[梵诡] 从 " .. dir .. " 加载了 " .. #list .. " 个梵诡")
            return list
        end
    end
    log("[梵诡] 没找到梵诡资源文件夹，试过：" .. table.concat(dirs, " ; "))
    return {}
end

local function famAssets()
    local loaded = {}
    pcall(function() loaded = famLoadAll() end)
    local map = {}
    local function put(s)
        if valid(s) then
            local id = s.SkillItemID
            if id and map[id] == nil then map[id] = s end
        end
    end
    for _, s in ipairs(loaded) do put(s) end
    for _, s in ipairs(FindAllOf("BCS_FamSkillItemDataAsset") or {}) do
        if valid(s) and isPureAsset(s) then put(s) end
    end
    local m = mainGame()
    if m then
        pcall(function() for _, s in ipairs(arrayToTable(m.CurrentFamSkills)) do put(s) end end)
        pcall(function() put(m.LastSuggestedFamSkill) end)
    end
    return map
end

-- 技能说明：按等级取说明文字（rank → 一行文字），去掉富文本标记
local function skillDescs(s)
    local out = {}
    pcall(function()
        s.SkillDataMap:ForEach(function(k, v)
            local sd = v:get()
            sd.RankDataMap:ForEach(function(rk, rv)
                local r = rk:get()
                if out[r] == nil then
                    local t = ftext(rv:get().SkillDescriptionMain)
                    if t ~= "" then
                        out[r] = (t:gsub("<[^>]*>", ""):gsub("[\r\n]+", " "):gsub("|", "/"))
                    end
                end
            end)
        end)
    end)
    return out
end

-- 梵诡说明：取最低等级那条
local function famDesc(s)
    local best, bestRank = "", nil
    for r, t in pairs(skillDescs(s)) do
        if bestRank == nil or r < bestRank then best, bestRank = t, r end
    end
    return best
end

------------------------------------------------------------------ 酒诡卡：无视醉酒度 / 固定等级
-- 在内存里改卡牌数据的门槛（不写存档）；原值按对象地址记下，关掉时还原
local TrickOrig = {}
-- 按卡ID记的原始数据：只从卡牌资源本体（没被复制过的）取。
-- 手牌里的卡是游戏复制出来的，复制时如果插件已经改过，抄到的就是改过的值，不能当原值用
local OrigById = {}
local MaxRank = nil

local function skillLib()
    local lib = nil
    pcall(function() lib = StaticFindObject("/Script/Bacchus.Default__BCS_SkillDataFunctionLibrary") end)
    if valid(lib) then return lib end
end

local function maxRank()
    if MaxRank then return MaxRank end
    local lib = skillLib()
    if lib then pcall(function() MaxRank = lib:GetMaxSkillRank() end) end
    if type(MaxRank) ~= "number" or MaxRank < 1 then MaxRank = nil; return 4 end
    return MaxRank
end

local BIG = 9999

-- 这张卡的等级：一共几级、最小的等级号（游戏数据可能从 0 也可能从 1 编号）
local function rankInfo(s)
    local keys, n, lo = {}, 0, nil
    pcall(function()
        s.SkillDataMap:ForEach(function(k, v)
            v:get().RankDataMap:ForEach(function(rk)
                local r = rk:get()
                if not keys[r] then keys[r] = true; n = n + 1 end
                if lo == nil or r < lo then lo = r end
            end)
        end)
    end)
    return n, lo or 1
end

-- 门槛值的方向事先不知道（绝对值 / 距上限 / 百分比），先猜一个，
-- 再用游戏自己的计算函数核对；不对就反过来，并记住这张卡的方向
local function applyTrick(s, o)
    local wantReq = TrickFree and o.reqSign * BIG or o.req
    if s.RequiredAlcohol ~= wantReq then s.RequiredAlcohol = wantReq end
    local n = #o.ranks
    for i = 1, n do
        local v = o.ranks[i]
        local rankOfIdx = (n >= o.count) and i or (i + (o.count - n))   -- 数组可能不含 1 级
        if TrickRank > 0 then
            -- 固定等级：这一级及以下的门槛都放开，更高的封死
            v = (rankOfIdx <= TrickRank) and o.rankSign * BIG or -o.rankSign * BIG
        elseif TrickFree and rankOfIdx == 1 then
            -- 原样 + 无视醉酒度：最低一级一律可用，更高等级仍按当前醉酒度（醉酒度变了等级跟着变）
            v = o.rankSign * BIG
        end
        if s.RankRequiredAlcohol[i] ~= v then s.RankRequiredAlcohol[i] = v end
    end
end

local function patchTrick(s, lib, m, canCheck)
    local a = addr(s)
    if not a then return end
    local o = TrickOrig[a]
    if not o then
        local id = nil
        pcall(function() id = s.SkillItemID end)
        local pure = isPureAsset(s)
        -- 复制出来的卡：直接用同ID资源本体的原值（同一份记录）
        if not pure and id and OrigById[id] then
            TrickOrig[a] = OrigById[id]
            applyTrick(s, OrigById[id])
            return
        end
        -- 没有资源本体的记录时，看自己的值像不像被改过；像就先不动，等资源本体记下后再处理
        local looksPatched = math.abs(s.RequiredAlcohol) >= BIG
        local arr0 = s.RankRequiredAlcohol
        for i = 1, #arr0 do if math.abs(arr0[i]) >= BIG then looksPatched = true end end
        if looksPatched then return end
        o = { req = s.RequiredAlcohol, mode = 0, ranks = {}, reqSign = -1, rankSign = -1 }
        if pure and id and OrigById[id] == nil then OrigById[id] = o end
        pcall(function() o.mode = s.RankRequiredAlcoholMode end)
        local arr = s.RankRequiredAlcohol
        for i = 1, #arr do o.ranks[i] = arr[i] end
        local cnt, lo = rankInfo(s)
        o.count = math.max(cnt, #o.ranks)
        o.base = lo   -- 游戏里最低一级的编号；对外一律换成从 1 开始
        -- “距上限”模式：原数据多数为正，说明是“上限 − 值”，容易的方向是大数
        if o.mode == 1 then
            local pos = 0
            for i = 1, #o.ranks do if o.ranks[i] > 0 then pos = pos + 1 end end
            if pos > #o.ranks / 2 then o.rankSign = 1 end
        end
        TrickOrig[a] = o
    end
    applyTrick(s, o)
    if not (canCheck and lib and m) then return end
    if TrickFree and not o.reqChecked then
        o.reqChecked = true
        local req = nil
        pcall(function() req = lib:GetEffectiveTrickRequiredAlcohol(m, s) end)
        if type(req) == "number" and req > 0 then o.reqSign = -o.reqSign; applyTrick(s, o) end
    end
    if TrickRank > 0 and #o.ranks > 0 and o.rankCheckedFor ~= TrickRank then
        o.rankCheckedFor = TrickRank
        local want = math.min(TrickRank, o.count)
        local rank = nil
        pcall(function() rank = lib:GetEffectiveTrickRank(m, s) end)
        if type(rank) == "number" then rank = rank - o.base + 1 end
        if type(rank) == "number" and rank ~= want then
            o.rankSign = -o.rankSign; applyTrick(s, o)
            local r2 = nil
            pcall(function() r2 = lib:GetEffectiveTrickRank(m, s) end)
            if type(r2) == "number" then r2 = r2 - o.base + 1 end
            if type(r2) == "number" and math.abs(r2 - want) > math.abs(rank - want) then o.rankSign = -o.rankSign; applyTrick(s, o) end
        end
    end
end

-- 让手上的卡重新判断能不能用（刷新卡面状态）
local function refreshCards()
    for _, c in ipairs(FindAllOf("BCS_SkillItem") or {}) do
        if valid(c) then pcall(function() c:HandleTrickUseConditionChanged() end) end
    end
end

local function patchAllTricks()
    if not TrickFree and TrickRank == 0 and next(TrickOrig) == nil then return end
    local lib, m = skillLib(), mainGame()
    local canCheck = inMatch()
    local p = progress()
    local seen = {}
    local function one(s)
        if valid(s) then
            local a = addr(s)
            if a and not seen[a] then seen[a] = true; pcall(patchTrick, s, lib, m, canCheck) end
        end
    end
    for _, s in pairs(trickAssets()) do one(s) end
    if p then for _, s in ipairs(arrayToTable(p.CurrentSkillItems)) do one(s) end end
    if canCheck then refreshCards() end
end

-- 记一条核对用的日志：改完后游戏实际算出的门槛和等级
local function logTrickCheck()
    local m, lib = mainGame(), skillLib()
    if not (m and lib) then return end
    local p = progress()
    for i, s in ipairs(p and arrayToTable(p.CurrentSkillItems) or {}) do
        if i > 3 then break end
        if valid(s) then
            local req, rank = "?", "?"
            pcall(function() req = lib:GetEffectiveTrickRequiredAlcohol(m, s) end)
            pcall(function() rank = lib:GetEffectiveTrickRank(m, s) end)
            local o = TrickOrig[addr(s)]
            log(string.format("[酒诡卡] %s 需要醉酒度=%s 等级=%s（原门槛 %s，等级门槛 %s，模式 %s，最高级 %s）",
                ftext(s.ItemName), tostring(req), tostring(rank), o and tostring(o.req) or "?",
                o and table.concat(o.ranks, ",") or "?", o and tostring(o.mode) or "?", tostring(maxRank())))
        end
    end
end

local function sortedKeys(map)
    local ids = {}
    for id in pairs(map) do ids[#ids + 1] = id end
    table.sort(ids)
    return ids
end

------------------------------------------------------------------ 杯子
-- 返回 {左, 中, 右}（拿不到时按 GlassesOnBoard 顺序）
local function boardGlasses()
    local m = mainGame()
    if not m or not valid(m.GlassPlacementHandler) then return {} end
    local h = m.GlassPlacementHandler
    local res = {}
    local ok = pcall(function()
        local l, c, r = h:GetGlassLeft(), h:GetGlassCenter(), h:GetGlassRight()
        if valid(l) then res[1] = l end
        if valid(c) then res[2] = c end
        if valid(r) then res[3] = r end
    end)
    if not ok or (res[1] == nil and res[2] == nil and res[3] == nil) then
        res = {}
        for i, g in ipairs(arrayToTable(h.GlassesOnBoard)) do
            if valid(g) and i <= 3 then res[i] = g end
        end
    end
    return res
end

local function openGlass(g)
    if valid(g) and not g.bIsOpenedToPlayer then
        g:OpenToPlayer(false, nil)
        FlippedByMod[#FlippedByMod + 1] = { glass = g, drink = addr(g.DrinkData) }
    end
end

-- 把插件翻开的杯子盖回去（杯子里的酒没换过才盖，避免盖掉游戏自己翻开的）
local function closeFlippedGlasses()
    local n = 0
    for _, e in ipairs(FlippedByMod) do
        local g = e.glass
        if valid(g) and g.bIsOpenedToPlayer and addr(g.DrinkData) == e.drink then
            pcall(function() g:CloseFromPlayer() end)
            n = n + 1
        end
    end
    FlippedByMod = {}
    return n
end

-- 以某种酒为模板复制一份，只给这一杯用
local function cloneDrink(src, outer)
    local ok, obj = pcall(function()
        return StaticConstructObject(src:GetClass(), outer, NAME_None, 0, 0, false, false, src)
    end)
    if ok and valid(obj) and obj.DrinkID == src.DrinkID then return obj end
    if not ok then log("复制失败：" .. tostring(obj)) end
    return nil
end

------------------------------------------------------------------ 选杯：指定梵·醺儿喝哪杯 / 多喝一杯
local PosName = { "左", "中", "右" }

-- 这杯被谁选了："player" / "enemy" / nil
local function selectorOf(g, pa, ba)
    local s = nil
    pcall(function() s = g.SelectedBy end)
    if not valid(s) then return nil end
    local a = addr(s)
    if a == pa then return "player" elseif a == ba then return "enemy" end
    return "other"
end

local function refreshOpened(g)
    if valid(g) and g.bIsOpenedToPlayer then
        pcall(function() g:CloseFromPlayer(); g:OpenToPlayer(false, nil) end)
    end
end

local function selections()
    local m = mainGame()
    local pa, ba = addr(m.Player), addr(m.Bartender)
    local gl = boardGlasses()
    local sel = {}
    for i = 1, 3 do if valid(gl[i]) then sel[i] = selectorOf(gl[i], pa, ba) end end
    return gl, sel, m
end

local function applySelectionTweaks(source)
    local gl, sel, m = selections()

    -- 记录选杯过程（排查用）
    local sig = string.format("%s/%s/%s", tostring(sel[1]), tostring(sel[2]), tostring(sel[3]))
    if sig ~= LastSelSig then
        LastSelSig = sig
        log(string.format("[选杯] 左=%s 中=%s 右=%s（%s，阶段 %s）", tostring(sel[1]), tostring(sel[2]), tostring(sel[3]),
            source, tostring(m.CurrentPhase)))
    end
    if FamPick == 0 and not DoubleWho then return end

    local enemyIdx, playerCount, free = nil, 0, {}
    for i = 1, 3 do
        if valid(gl[i]) then
            if sel[i] == "enemy" then enemyIdx = enemyIdx or i
            elseif sel[i] == "player" then playerCount = playerCount + 1
            elseif sel[i] == nil then free[#free + 1] = i end
        end
    end

    -- 1) 梵·醺儿选好之后，把她那杯和指定那杯的酒对调
    if FamPick ~= 0 and enemyIdx then
        local t = FamPick
        FamPick = 0
        local tg = gl[t]
        if t == enemyIdx then
            Notices[#Notices + 1] = "梵·醺儿正好选了" .. PosName[t] .. "杯"
        elseif sel[t] == "player" then
            Notices[#Notices + 1] = PosName[t] .. "杯已经被玩家选了，没能让梵·醺儿喝它"
        elseif valid(tg) and valid(gl[enemyIdx]) then
            local eg = gl[enemyIdx]
            local a, b = eg.DrinkData, tg.DrinkData
            eg.DrinkData = b
            tg.DrinkData = a
            refreshOpened(eg); refreshOpened(tg)
            Notices[#Notices + 1] = string.format("梵·醺儿改喝%s杯的「%s」%d 度", PosName[t], ftext(b.DrinkName), b.Alcohol)
        end
        log("[指定喝杯] " .. tostring(Notices[#Notices]))
        -- 对调后重新读一遍
        gl, sel = selections()
        free = {}
        playerCount, enemyIdx = 0, nil
        for i = 1, 3 do
            if valid(gl[i]) then
                if sel[i] == "enemy" then enemyIdx = enemyIdx or i
                elseif sel[i] == "player" then playerCount = playerCount + 1
                elseif sel[i] == nil then free[#free + 1] = i end
            end
        end
    end

    -- 2) 双方都选好、只剩一杯时，剩下那杯也算梵·醺儿选的（她一次喝两杯）
    if DoubleWho == "enemy" and enemyIdx and playerCount >= 1 and #free == 1 then
        DoubleWho = nil
        local g = gl[free[1]]
        do
            pcall(function() g:Select(m.Bartender) end)
            local _, sel2 = selections()
            if sel2[free[1]] == "enemy" then
                Notices[#Notices + 1] = string.format("梵·醺儿这回合多喝一杯：%s杯「%s」%d 度", PosName[free[1]],
                    ftext(g.DrinkData.DrinkName), g.DrinkData.Alcohol)
            else
                Notices[#Notices + 1] = "梵·醺儿多喝一杯没有生效（游戏没接受第二杯）"
            end
        end
        log("[多喝一杯] " .. Notices[#Notices])
    end
end

-- 尝试挂在梵·醺儿选杯的函数上，选完立刻处理（挂不上就靠主循环轮询）
local function tryHook()
    if HookTried then return end
    HookTried = true
    local ok, err = pcall(function()
        RegisterHook("/Script/Bacchus.BCS_BartenderSelectGlassAlgorithmDataAsset:SelectGlass", function() end, function()
            pcall(applySelectionTweaks, "hook")
        end)
    end)
    log("选杯钩子：" .. (ok and "已挂上" or ("没挂上 " .. tostring(err))))
end

------------------------------------------------------------------ 状态输出（给悬浮窗）
local function writeFile(path, text)
    local f = io.open(path, "w")
    if f then f:write(text); f:close() end
end

local function writeLists()
    local lines = {}
    local drinks = drinkAssets()
    for _, id in ipairs(sortedKeys(drinks)) do
        local d = drinks[id]
        lines[#lines + 1] = string.format("D|%d|%s|%d", id, ftext(d.DrinkName), d.Alcohol)
    end
    local tricks = trickAssets()
    for _, id in ipairs(sortedKeys(tricks)) do
        lines[#lines + 1] = string.format("T|%d|%s", id, ftext(tricks[id].ItemName))
        -- 各等级的效果说明：TD|卡ID|等级|说明
        local descs = skillDescs(tricks[id])
        local rk = {}
        for r in pairs(descs) do rk[#rk + 1] = r end
        table.sort(rk)
        -- 等级一律从 1 开始导出（Lv1 / Lv2 / Lv3 / MAX）
        for i, r in ipairs(rk) do lines[#lines + 1] = string.format("TD|%d|%d|%s", id, i, descs[r]) end
    end
    local fams = famAssets()
    for _, id in ipairs(sortedKeys(fams)) do
        local s = fams[id]
        local name = ftext(s.ItemName)
        -- 跳过游戏里没做完的梵诡（没有名称，显示成 <MISSING STRING TABLE ENTRY>）
        if name ~= "" and not name:find("MISSING", 1, true) then
            lines[#lines + 1] = string.format("F|%d|%s|%s", id, (name:gsub("|", "/")), famDesc(s))
        end
    end
    writeFile(LISTS_FILE, table.concat(lines, "\n") .. "\n")
    return #sortedKeys(drinks), #sortedKeys(tricks), #sortedKeys(fams)
end

local function buildState()
    local lines = {}
    local match = inMatch()
    lines[#lines + 1] = "match|" .. (match and "1" or "0")
    lines[#lines + 1] = "flip|" .. (AutoFlip and "1" or "0")
    lines[#lines + 1] = "trick|" .. (TrickFree and 1 or 0) .. "|" .. TrickRank
    local p = progress()
    if p then
        lines[#lines + 1] = "coin|" .. tostring(p.CurrentCoins)
        -- 玩家现在手上的酒诡卡
        for i, s in ipairs(arrayToTable(p.CurrentSkillItems)) do
            if valid(s) then
                local id, name = 0, "?"
                pcall(function() id = s.SkillItemID; name = ftext(s.ItemName) end)
                lines[#lines + 1] = string.format("hand|%d|%d|%s", i, id, name)
            end
        end
    end
    if match then
        local m = mainGame()
        local ps, es = m.Player.DrinkerStatus, m.Bartender.DrinkerStatus
        if valid(ps) then lines[#lines + 1] = string.format("player|%d|%d", ps.AlcoholCurrent, ps.AlcoholMax) end
        if valid(es) then lines[#lines + 1] = string.format("enemy|%d|%d", es.AlcoholCurrent, es.AlcoholMax) end
        local gl, sel = selections()
        local any = false
        for i = 1, 3 do
            local g = gl[i]
            if valid(g) and valid(g.DrinkData) then
                any = true
                local d = g.DrinkData
                local s = sel[i] == "player" and "p" or (sel[i] == "enemy" and "e" or "-")
                lines[#lines + 1] = string.format("glass|%d|%d|%s|%d|%s|%s", i, d.DrinkID, ftext(d.DrinkName), d.Alcohol,
                    g.bIsOpenedToPlayer and "1" or "0", s)
            end
        end
        -- 准备阶段还没倒杯：显示这回合备好的酒
        if not any then
            local list = arrayToTable(m.PlayerDrinksPlayedThisRound)
            if #list == 0 then list = arrayToTable(m.PlayerDrinkHand) end
            for i, d in ipairs(list) do
                if i <= 6 and valid(d) then
                    lines[#lines + 1] = string.format("prep|%d|%d|%s|%d", i, d.DrinkID, ftext(d.DrinkName), d.Alcohol)
                end
            end
        end
        lines[#lines + 1] = "added|" .. #AddedCards
        lines[#lines + 1] = "fampick|" .. FamPick
        lines[#lines + 1] = "double|" .. (DoubleWho or "none")
        -- 梵诡：计量槽和当前生效的梵诡
        pcall(function()
            local gmax = 3
            pcall(function() gmax = m:GetFamRuleGaugeMax() end)
            lines[#lines + 1] = string.format("famgauge|%d|%d", m.FamRuleGauge, gmax)
        end)
        pcall(function()
            for _, s in ipairs(arrayToTable(m.CurrentFamSkills)) do
                if valid(s) then
                    lines[#lines + 1] = string.format("famactive|%d|%s", s.SkillItemID, (ftext(s.ItemName):gsub("|", "/")))
                end
            end
        end)
    end
    return table.concat(lines, "\n") .. "\n"
end

------------------------------------------------------------------ 收回插件加的卡
local function removeAddedCards()
    if #AddedCards == 0 then return 0 end
    local p = progress()
    local n = 0
    if p then
        local inHand = {}
        for _, s in ipairs(arrayToTable(p.CurrentSkillItems)) do
            local a = addr(s); if a then inHand[a] = s end
        end
        for _, s in ipairs(AddedCards) do
            local a = addr(s)
            if a and inHand[a] then
                pcall(function() p:RemoveCurrentSkillItem(inHand[a]) end)
                n = n + 1
            end
        end
    end
    AddedCards = {}
    log("对局结束，收回插件加的酒诡卡 " .. n .. " 张")
    return n
end

------------------------------------------------------------------ 命令
local Commands = {}

Commands.help = function(out)
    out("bt_flip on|off | bt_glass <1-3> <酒ID> <度数> | bt_drinks | bt_tricks | bt_addtrick <卡ID> [数量] | bt_removetrick <第几张>|all | bt_coin <数量> | bt_setcoin <数量> | bt_fampick 0-3 | bt_double none|enemy | bt_alc player|enemy <值> | bt_max player|enemy <值> | bt_famset <梵诡ID> [第二个ID] | bt_famclear | bt_trickfree on|off | bt_trickrank 0|等级|99")
end

-- 酒诡卡无视醉酒度：bt_trickfree on|off
Commands.trickfree = function(out, args)
    local a = args[1]
    if a == "on" then TrickFree = true elseif a == "off" then TrickFree = false else TrickFree = not TrickFree end
    Settings.trickfree = TrickFree and "1" or "0"; saveSettings()
    pcall(patchAllTricks); pcall(logTrickCheck)
    out("酒诡卡无视醉酒度：" .. (TrickFree and "开" or "关"))
end

-- 酒诡卡固定等级：bt_trickrank 0（原样）| 1~最高级 | 99（MAX）
Commands.trickrank = function(out, args)
    local v = tonumber(args[1] or "")
    if not v then out("用法：bt_trickrank 0|等级|99"); return end
    TrickRank = math.max(0, math.min(99, math.floor(v)))
    Settings.trickrank = tostring(TrickRank); saveSettings()
    pcall(patchAllTricks); pcall(logTrickCheck)
    out("酒诡卡使用等级：" .. (TrickRank == 0 and "原样（按醉酒度）" or (TrickRank >= 99 and "MAX" or (TrickRank .. " 级"))))
end

Commands.flip = function(out, args)
    local a = args[1]
    if a == "on" then AutoFlip = true elseif a == "off" then AutoFlip = false else AutoFlip = not AutoFlip end
    saveAutoFlip(AutoFlip)
    if AutoFlip then
        if inMatch() then for _, g in pairs(boardGlasses()) do pcall(openGlass, g) end end
        out("自动翻开三杯：开（一直保留，直到你关掉）")
    else
        local n = closeFlippedGlasses()
        out("自动翻开三杯：关" .. (n > 0 and ("，已盖回 " .. n .. " 杯") or ""))
    end
end

Commands.glass = function(out, args)
    local pos, id, alc = tonumber(args[1]), tonumber(args[2]), tonumber(args[3])
    if not pos or not id or pos < 1 or pos > 3 then out("用法：bt_glass <位置1-3> <酒ID> <度数>"); return end
    if not inMatch() then out("当前不在对局中"); return end
    local g = boardGlasses()[pos]
    if not valid(g) then out("这个位置现在没有杯子"); return end
    local src = drinkAssets()[id]
    if not src then out("没找到酒ID " .. id); return end
    local copy = cloneDrink(src, g)
    if not copy then out("复制酒数据失败，换杯没有生效"); return end
    if alc then copy.Alcohol = math.floor(alc); copy.DefaultAlcohol = math.floor(alc) end
    local wasOpen = g.bIsOpenedToPlayer
    g.DrinkData = copy
    -- 刷新杯子上显示的数字
    if wasOpen then
        -- 原来就是翻开的：盖上再翻开，刷新数字（不算插件翻开的）
        pcall(function() g:CloseFromPlayer(); g:OpenToPlayer(false, nil) end)
    elseif AutoFlip then
        pcall(openGlass, g)
    end
    local names = { "左", "中", "右" }
    out(string.format("%s杯已换成「%s」%d 度", names[pos], ftext(copy.DrinkName), copy.Alcohol))
end

Commands.drinks = function(out)
    local drinks = drinkAssets()
    if next(drinks) == nil then out("还没加载到任何酒"); return end
    for _, id in ipairs(sortedKeys(drinks)) do
        out(string.format("酒ID %-5d %s  %d 度", id, ftext(drinks[id].DrinkName), drinks[id].Alcohol))
    end
end

Commands.tricks = function(out)
    local tricks = trickAssets()
    if next(tricks) == nil then out("还没加载到任何酒诡卡"); return end
    for _, id in ipairs(sortedKeys(tricks)) do
        out(string.format("卡ID %-5d %s", id, ftext(tricks[id].ItemName)))
    end
end

Commands.addtrick = function(out, args)
    local id, count = tonumber(args[1]), tonumber(args[2] or "1") or 1
    if not id then out("用法：bt_addtrick <卡ID> [数量]"); return end
    local p = progress()
    if not p or not inMatch() then out("当前不在对局中，加卡只能在对局里用"); return end
    local s = trickAssets()[id]
    if not s then out("没找到卡ID " .. id); return end
    count = math.max(1, math.min(count, 20))
    local before = {}
    for _, c in ipairs(arrayToTable(p.CurrentSkillItems)) do local a = addr(c); if a then before[a] = true end end
    for _ = 1, count do p:AddCurrentSkillItemAllowOverLimit(s) end
    local added = 0
    for _, c in ipairs(arrayToTable(p.CurrentSkillItems)) do
        local a = addr(c)
        if a and not before[a] then AddedCards[#AddedCards + 1] = c; added = added + 1 end
    end
    pcall(function() p:NotifyCurrentSkillItemsRearranged() end)
    out(string.format("已添加 %d 张「%s」（对局结束自动收回）", added, ftext(s.ItemName)))
end

-- 删除玩家手上的酒诡卡：bt_removetrick <第几张> <卡ID>，或 bt_removetrick all
Commands.removetrick = function(out, args)
    local p = progress()
    if not p then out("找不到玩家进度"); return end
    local hand = {}
    for _, s in ipairs(arrayToTable(p.CurrentSkillItems)) do if valid(s) then hand[#hand + 1] = s end end
    if #hand == 0 then out("手上没有酒诡卡"); return end
    local targets = {}
    if args[1] == "all" then
        targets = hand
    else
        local idx, id = tonumber(args[1]), tonumber(args[2])
        if not idx then out("用法：bt_removetrick <第几张> [卡ID] 或 bt_removetrick all"); return end
        local s = hand[idx]
        -- 手牌顺序变过时，按卡ID找
        if id and (not s or s.SkillItemID ~= id) then
            s = nil
            for _, c in ipairs(hand) do if c.SkillItemID == id then s = c; break end end
        end
        if not s then out("没找到这张卡，手牌可能已经变了"); return end
        targets = { s }
    end
    local names = {}
    for _, s in ipairs(targets) do
        local a = addr(s)
        local name = ftext(s.ItemName)
        local ok = pcall(function() p:RemoveCurrentSkillItem(s) end)
        if ok then
            names[#names + 1] = name
            for i = #AddedCards, 1, -1 do if addr(AddedCards[i]) == a then table.remove(AddedCards, i) end end
        end
    end
    pcall(function() p:NotifyCurrentSkillItemsRearranged() end)
    if #names == 0 then out("删除失败") 
    elseif #names == 1 then out("已删除手牌「" .. names[1] .. "」")
    else out("已删除 " .. #names .. " 张手牌") end
end

Commands.coin = function(out, args)
    local n = tonumber(args[1])
    if not n then out("用法：bt_coin <数量>"); return end
    local p = progress()
    if not p then out("找不到玩家进度"); return end
    p:AddCoin(math.floor(n))
    out(string.format("硬币 %+d，现在 %d", n, p.CurrentCoins))
end

Commands.setcoin = function(out, args)
    local n = tonumber(args[1])
    if not n or n < 0 then out("用法：bt_setcoin <数量>"); return end
    local p = progress()
    if not p then out("找不到玩家进度"); return end
    -- 不超过游戏的硬币上限（一般是 999）
    local cap = 999
    pcall(function() local m = mainGame(); if m and valid(m.MainGameRule) and m.MainGameRule.MaxCoins > 0 then cap = m.MainGameRule.MaxCoins end end)
    n = math.min(math.floor(n), cap)
    local before = p.CurrentCoins
    p:AddCoin(n - before)
    out(string.format("硬币 %d → %d", before, p.CurrentCoins))
end

Commands.fampick = function(out, args)
    local t = tonumber(args[1])
    if not t or t < 0 or t > 3 then out("用法：bt_fampick 0|1|2|3"); return end
    FamPick = math.floor(t)
    if FamPick == 0 then out("梵·醺儿选杯：不指定（照游戏原样）")
    else out("等梵·醺儿选杯时，让她喝" .. PosName[FamPick] .. "杯（生效一次）") end
end

Commands.double = function(out, args)
    local w = args[1]
    if w == "enemy" then
        DoubleWho = w
        out("梵·醺儿这回合多喝一杯：双方选完后，剩下那杯也归她")
    elseif w == "player" then
        out("玩家多喝一杯已取消（游戏里只能加度数，不会额外给卡）")
    elseif w == "none" then
        DoubleWho = nil
        out("已取消多喝一杯")
    else
        out("用法：bt_double none|enemy")
    end
end

-- 发动选中的梵诡（当前回合起生效）。游戏的 ApplyFamSkill 每次只留最后一个，
-- 同时两个要用 ApplyFamSkillCombo；游戏没有三个以上的接口，所以最多两个。
Commands.famset = function(out, args)
    if not inMatch() then out("对局中才能设定梵诡"); return end
    local m = mainGame()
    local fams = famAssets()
    local picks = {}
    for i = 1, math.min(#args, 2) do
        local s = fams[tonumber(args[i]) or -1]
        if not s then out("找不到梵诡 ID " .. tostring(args[i]) .. "，先点「刷新列表」"); return end
        picks[#picks + 1] = s
    end
    if #picks == 0 then out("用法：bt_famset <梵诡ID> [第二个梵诡ID]"); return end
    if #args > 2 then out("游戏最多同时生效两个梵诡，只发动前两个") end
    local ok, err = pcall(function()
        if #picks == 2 then m:ApplyFamSkillCombo(picks[1], picks[2]) else m:ApplyFamSkill(picks[1]) end
    end)
    if not ok then out("发动失败：" .. tostring(err)) end
    local now = {}
    for _, s in ipairs(arrayToTable(m.CurrentFamSkills)) do
        if valid(s) then now[#now + 1] = ftext(s.ItemName) end
    end
    local names = {}
    for _, s in ipairs(picks) do names[#names + 1] = "「" .. ftext(s.ItemName) .. "」" end
    out("已发动梵诡 " .. table.concat(names, " + ") .. "；现在生效：" .. (#now > 0 and table.concat(now, "、") or "（游戏没报告）"))
    log("[梵诡] 设定 " .. table.concat(names, " + ") .. "，CurrentFamSkills=" .. table.concat(now, "、"))
end

-- 清除当前生效的梵诡：用游戏的 CancelFamSkillAbilities 取消效果，再清空当前梵诡列表
Commands.famclear = function(out)
    if not inMatch() then out("对局中才能清除梵诡"); return end
    local m = mainGame()
    local before = {}
    for _, s in ipairs(arrayToTable(m.CurrentFamSkills)) do
        if valid(s) then before[#before + 1] = ftext(s.ItemName) end
    end
    if #before == 0 then out("现在没有生效的梵诡"); return end
    local lib = nil
    pcall(function() lib = StaticFindObject("/Script/Bacchus.Default__BCS_AbilitySystemFunctionLibrary") end)
    local okCancel, errCancel = false, "找不到 BCS_AbilitySystemFunctionLibrary"
    if valid(lib) then
        okCancel, errCancel = pcall(function() lib:CancelFamSkillAbilities(m) end)
    end
    local okEmpty = pcall(function() m.CurrentFamSkills:Empty() end)
    local after = {}
    for _, s in ipairs(arrayToTable(m.CurrentFamSkills)) do
        if valid(s) then after[#after + 1] = ftext(s.ItemName) end
    end
    if #after == 0 then
        out("已清除梵诡：" .. table.concat(before, "、") .. (okCancel and "" or "（取消效果时出错：" .. tostring(errCancel) .. "）"))
    else
        out("清除没有完全成功，现在还生效：" .. table.concat(after, "、"))
    end
    log(string.format("[梵诡] 清除 %s；取消效果=%s 清空列表=%s 剩余=%s", table.concat(before, "、"),
        tostring(okCancel) .. (okCancel and "" or ("/" .. tostring(errCancel))), tostring(okEmpty), table.concat(after, "、")))
end

local function drinkerStatus(who)
    if not inMatch() then return nil end
    local m = mainGame()
    local d = (who == "enemy") and m.Bartender or m.Player
    if valid(d) and valid(d.DrinkerStatus) then return d.DrinkerStatus end
end

local WhoName = { player = "玩家", enemy = "梵·醺儿" }

Commands.alc = function(out, args)
    local who, v = args[1], tonumber(args[2])
    if not WhoName[who] or not v then out("用法：bt_alc player|enemy <数值>"); return end
    local st = drinkerStatus(who)
    if not st then out("当前不在对局中"); return end
    st:SetCurrentAlcohol(math.floor(v), true)
    out(string.format("%s醉酒度 → %d / %d", WhoName[who], st.AlcoholCurrent, st.AlcoholMax))
end

Commands.max = function(out, args)
    local who, v = args[1], tonumber(args[2])
    if not WhoName[who] or not v then out("用法：bt_max player|enemy <数值>"); return end
    v = math.floor(v)
    local st = drinkerStatus(who)
    if who == "player" then
        -- 玩家酒精上限：写进存档（永久），在对局里同时改当前这局
        local p = progress()
        if not p then out("找不到玩家进度"); return end
        -- 存档里的上限 = 基础值 + 各种加成，这里按“差值”调整基础值，让实际上限变成 v
        local eff = p:GetAlcoholMax()
        p:AddAlcoholMax(v - eff)
        pcall(function() p:RefreshEffectiveAlcoholMax() end)
        local newEff = p:GetAlcoholMax()
        if st then st:SetAlcoholMax(v) end
        out(string.format("玩家醉酒度上限 %d → %d（永久；本局 %d）", eff, newEff, st and st.AlcoholMax or newEff))
    else
        if not st then out("当前不在对局中"); return end
        st:SetAlcoholMax(v)
        out(string.format("梵·醺儿醉酒度上限 → %d（当局）", st.AlcoholMax))
    end
end

Commands.export = function(out)
    local nd, nt, nf = writeLists()
    out(string.format("已导出 %d 种酒、%d 张酒诡卡、%d 个梵诡", nd, nt, nf or 0))
end

-- 开发自检用
Commands.info = function(out)
    local p = progress()
    if p then
        local eff = "?"
        pcall(function() eff = tostring(p:GetAlcoholMax()) end)
        out(string.format("CurrentAlcoholMax=%d PersistentBonus=%d GetAlcoholMax=%s Coins=%d", p.CurrentAlcoholMax,
            p.PersistentAlcoholMaxBonus, eff, p.CurrentCoins))
    end
    out("inMatch=" .. tostring(inMatch()))
end

local function runCommand(name, args, out)
    local fn = Commands[name]
    if not fn then out("未知命令 bt_" .. name); return end
    local ok, err = pcall(fn, out, args)
    if not ok then out("出错：" .. tostring(err)) end
end

------------------------------------------------------------------ F10 控制台
for name in pairs(Commands) do
    RegisterConsoleCommandHandler("bt_" .. name, function(FullCommand, Parameters, Ar)
        local args = {}
        for i = 1, #Parameters do args[i] = Parameters[i] end
        runCommand(name, args, function(s) log(s); pcall(function() Ar:Log(s) end) end)
        return true
    end)
end

------------------------------------------------------------------ 主循环：命令通道 + 自动翻杯 + 状态输出
local tick = 0
LoopAsync(300, function()
    tick = tick + 1
    -- 先把 cmd.txt 改名再读，避免和悬浮窗同时写
    local text = nil
    if os.rename(CMD_FILE, CMD_WORK) then
        local f = io.open(CMD_WORK, "r")
        if f then text = f:read("*a"); f:close() end
        os.remove(CMD_WORK)
    end

    ExecuteInGameThread(function()
        local ok, err = pcall(function()
            local match = inMatch()
            if WasInMatch and not match then
                removeAddedCards()
                -- 自动翻杯跨局保留；只清掉这局翻过的杯子记录
                FlippedByMod = {}
                FamPick, DoubleWho, LastSelSig = 0, nil, ""
            end
            -- 进入对局时重新导出列表（梵诡数据进对局才加载）
            if match and not WasInMatch then pcall(writeLists); pcall(patchAllTricks); pcall(logTrickCheck) end
            -- 酒诡卡门槛：新加载的卡也要改（每 3 秒左右补一次）
            if tick % 10 == 5 then pcall(patchAllTricks) end
            WasInMatch = match

            if match then
                tryHook()
                if AutoFlip then
                    for _, g in pairs(boardGlasses()) do pcall(openGlass, g) end
                end
                local okSel, errSel = pcall(applySelectionTweaks, "loop")
                if not okSel then log("选杯处理出错：" .. tostring(errSel)) end
            end

            if (text and text:match("%S")) or #Notices > 0 then
                local results = {}
                local function out(s) log(s); results[#results + 1] = s end
                for _, s in ipairs(Notices) do results[#results + 1] = s end
                Notices = {}
                text = text or ""
                for line in text:gmatch("[^\r\n]+") do
                    local words = {}
                    for w in line:gmatch("%S+") do words[#words + 1] = w end
                    if #words > 0 then
                        local name = words[1]:gsub("^bt_", "")
                        table.remove(words, 1)
                        runCommand(name, words, out)
                    end
                end
                ResultSeq = ResultSeq + 1
                writeFile(RESULT_FILE, ResultSeq .. "\n" .. table.concat(results, "\n") .. "\n")
            end

            -- 状态有变化才写文件
            local st = buildState()
            if st ~= LastState then writeFile(STATE_FILE, st); LastState = st end

            -- 启动后约 6 秒导出一次列表
            if tick == 20 then writeLists() end
        end)
        if not ok then log("循环出错：" .. tostring(err)) end
    end)
    return false
end)

-- 清掉旧版本留下的文件
os.remove(MOD_DIR .. "alcohol.cfg")
os.remove(MOD_DIR .. "out.txt")

-- 游戏启动后自动打开悬浮窗（悬浮窗自己保证只开一个，游戏关了它也会退出）
ExecuteWithDelay(5000, function()
    local exe = (MOD_DIR .. "BacchusOverlay.exe"):gsub("/", "\\")
    local f = io.open(exe, "r")
    if f then
        f:close()
        os.execute('start "" "' .. exe .. '"')
        log("已启动悬浮窗")
    else
        log("没找到悬浮窗程序 " .. exe)
    end
end)

log("已加载（悬浮窗版）。")
