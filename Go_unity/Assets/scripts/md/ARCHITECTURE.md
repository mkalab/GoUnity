# ARCHITECTURE.md

## Sơ đồ tổng thể

```
┌─────────────────────────────────────────────────┐
│                  Unity Client                    │
│                                                  │
│  ┌────────────┐    ┌────────────────────────┐   │
│  │AccountMgr  │◄──►│      SaveManager       │   │
│  │(HTTP REST) │    │  (go_save_v1 JSON)     │   │
│  └────────────┘    └────────────────────────┘   │
│                                                  │
│  ┌────────────┐    ┌────────────────────────┐   │
│  │NetworkMgr  │◄──►│  GoWebSocketHandler    │   │
│  │(WebSocket) │    │  (server-side)         │   │
│  └────────────┘    └────────────────────────┘   │
│        │                                         │
│  ┌─────▼──────┐    ┌────────────────────────┐   │
│  │GameManager │◄──►│    GoBoardView         │   │
│  │(orchestrator)    │    (uGUI renderer)     │   │
│  └────────────┘    └────────────────────────┘   │
└─────────────────────────────────────────────────┘
              │ HTTP REST          │ WebSocket
              ▼                   ▼
┌─────────────────────────────────────────────────┐
│               ASP.NET Core Backend               │
│                                                  │
│  AccountController    GoWebSocketHandler         │
│        │                     │                   │
│  UserService         MatchmakingService          │
│        │             GameStateService            │
│        │             MatchRepository             │
│        └─────────────────────┘                  │
│                      │                           │
│               Database (Dapper)                  │
│                      │                           │
│                  PostgreSQL                      │
└─────────────────────────────────────────────────┘
```

---

## Client — Components và trách nhiệm

### Bootstrap GameObject (DontDestroyOnLoad)
Chứa các singleton sống suốt vòng đời app, theo thứ tự Awake phải chạy đúng:

| Thứ tự | Component | Trách nhiệm |
|--------|-----------|-------------|
| 1 | `SaveManager` | Load JSON từ PlayerPrefs trước tất cả |
| 2 | `ServerConfig` | Cung cấp `HttpBaseUrl`, `WsHost` |
| 3 | `AccountManager` | Đọc UserId từ SaveManager, FetchProfile |
| 4 | `NetworkManager` | WebSocket, events |
| 5 | `MainThread` | Queue dispatcher cho callback từ thread khác |
| 6 | `AvatarRegistry` | Lookup AvatarData SO theo avatarId |
| 7 | `AudioManager` | Pool SFX, fade music |
| 8 | `NavigationManager` | Back stack scene |

**Quan trọng:** Script Execution Order hoặc component order trong Inspector phải đảm bảo `SaveManager` → `ServerConfig` → `AccountManager`.

---

### Layer Game Logic (thuần C#, không Unity dependency)

```
BoardState       — Grid trạng thái bàn cờ, flood fill group/liberty
MoveValidator    — Stateless: validate bounds/occupied/suicide/ko, simulate move
GameState        — Snapshot trạng thái ván: board, captures, turn, gameOver
MoveRecord       — Snapshot 1 nước đi (để Undo): boardBefore, koBefore, captured
GameHistory      — Stack MoveRecord, export SGF
```

### Layer Unity (giao tiếp Unity API)

```
GoBoardView      — Render bàn cờ uGUI, xử lý click → emit event OnIntersectionClicked
GameManager      — Orchestrator: nhận click/network → validate → apply → update View + UI
UIController     — Game scene UI: turn text, capture count, timer, game over panel
```

### Layer Navigation

```
NavigationManager    — Stack<SceneId>, NavigateTo(), GoBack(), LockBack()/UnlockBack()
                       HandleSceneLoaded KHÔNG gọi UnlockBack (tránh race với GameManager.Start)
EdgeSwipeBackHandler — Bắt Escape + swipe cạnh trái → GoBack()
BackButtonController — Nút Back UI, dùng CanvasGroup để ẩn/hiện (không SetActive)
                       Subscribe OnBackLockChanged để tự update
```

### Layer Account

```
AccountManager   — HTTP REST (UnityWebRequest):
                   CreateNewAccount, RecoverAccount, FetchProfile, GenerateRecoveryCode
                   Đọc/ghi qua SaveManager, không dùng PlayerPrefs trực tiếp
SaveManager      — Singleton: load/save SaveData (1 JSON blob: userId, passcode, avatarId,
                   musicVolume, sfxVolume). Migration tự động từ legacy PlayerPrefs keys.
ServerConfig     — baseUrl (HTTP) và wsHost (WebSocket) tập trung, đọc bởi AccountManager
                   và NetworkManager
```

### Layer Audio

```
SoundData (SO)          — AudioClip[], volume, pitchRange, loop, mixerGroup
SoundEventChannel (SO)  — event Action<SoundData, Vector3?> OnSoundRequested + RaiseEvent()
AudioManager            — Subscribe channels, pool 10 AudioSource, fade music
AudioSettingsController — Đọc SaveData.musicVolume/sfxVolume khi Start(), ghi khi slider thay đổi
                          Dùng log10 để convert linear→dB cho AudioMixer
```

**Pattern:** `GoBoardView.PlaceStone()` → `sfxChannel.RaiseEvent(stonePlacedSound)` → `AudioManager.PlaySFX()`. Không gọi `AudioManager.Instance` trực tiếp.

---

## Backend — Components và trách nhiệm

### DI Lifetime quan trọng

```csharp
// Singleton — sống suốt vòng đời app server
AddSingleton<Database>()
AddSingleton<MatchmakingService>()
AddSingleton<GameStateService>()
AddSingleton<MatchRepository>()

// Scoped — tạo mới mỗi WebSocket request
AddScoped<GoWebSocketHandler>()
AddScoped<UserService>()
```

**Lý do GoWebSocketHandler là Scoped:** Mỗi kết nối WS là 1 request HTTP upgrade. Nếu Singleton sẽ có "captive dependency" với UserService (Scoped trong Singleton → throw lúc resolve).

### GoWebSocketHandler — luồng xử lý

```
HandleAsync()
  → Xác thực userId qua query string
  → Gán connId = Guid mới
  → Kiểm tra reconnect (FindMatchIdByUser)
  │   ↳ Nếu có: HandleReconnect() → gửi toàn bộ board state về client
  │   ↳ Nếu không: gửi profile event
  → Vòng lặp nhận message:
  │   join_queue  → HandleJoinQueue → TryMatch → tạo match → ScheduleTimeout
  │   send_move   → ValidateMove (lock) → SaveMoveAsync → BroadcastTurnUpdate → relay
  │   pass        → ApplyPass (lock) → SavePassAsync → relay / EndMatch
  │   resign      → HandleResign → EndMatch
  → finally: Dequeue, StartReconnectWindow (30s grace) → HandleResign nếu hết giờ
```

### GameStateService — in-memory, không persist

```
ServerGameState:
  Board, KoBoard          — bàn cờ server (source of truth)
  IsBlackTurn, MoveNumber
  BlackMainMs, WhiteMainMs — đồng hồ GoQuest style
  IncrementMs              — 1000ms
  TurnStartUtc             — thời điểm bắt đầu lượt hiện tại
  TimerCts                 — CancellationToken cho timeout task
  BlackConnId, WhiteConnId — connId hiện tại (thay đổi khi reconnect)
  DisconnectedPlayerId      — null nếu cả 2 đang kết nối
  ReconnectCts             — CancellationToken cho grace window 30s
  LastMoveCol, LastMoveRow  — để gửi về client khi reconnect
```

### MatchRepository — tất cả SQL

```
CreateMatchAsync    — INSERT INTO matches
SaveMoveAsync       — INSERT INTO moves (nước đặt quân)
SavePassAsync       — INSERT INTO moves (is_pass = true)
FinishMatchAsync    — UPDATE matches SET status='finished', result, winner_id, ended_at
```

---

## Database Schema (tóm tắt)

```sql
users (id uuid PK, username varchar(30) UNIQUE, rating int, wins, losses, draws,
       avatar_id smallint, recovery_code_hash varchar(64), recovery_code_created_at)

matches (id uuid PK, black_player_id uuid FK, white_player_id uuid FK,
         board_size smallint, main_time_seconds int, increment_seconds int,
         status varchar(20) DEFAULT 'ongoing', result varchar(20),
         winner_id uuid, started_at, ended_at)

moves (id bigserial PK, match_id uuid FK, move_number int, is_black bool,
       col smallint, row smallint, is_pass bool DEFAULT false,
       black_time_left float, white_time_left float, created_at)

match_queue (id uuid PK, user_id uuid FK, board_size smallint,
             increment_seconds int, joined_at)

rating_history (id bigserial PK, user_id uuid FK, match_id uuid FK,
                old_rating int, new_rating int, change int, created_at)

katago_analysis (id bigserial PK, match_id uuid FK, ...)  -- chưa implement
```

---

## Wire Format WebSocket

**Client → Server:**
```json
{ "event": "join_queue",  "data": { "boardSize": 9 } }
{ "event": "send_move",   "data": { "matchId": "...", "x": 3, "y": 4, "moveNumber": 1 } }
{ "event": "pass",        "data": { "matchId": "...", "moveNumber": 2 } }
{ "event": "resign",      "data": { "matchId": "..." } }
{ "event": "leave_queue", "data": {} }
```

**Server → Client:**
```json
{ "event": "profile",              "data": { "id": "...", "username": "...", "rating": 750, "avatarId": 1 } }
{ "event": "match_found",          "data": { "matchId": "...", "room": "...", "color": "black", "boardSize": 9,
                                              "opponent": { "username": "...", "rating": 750 },
                                              "time": { "mainTimeSeconds": 180, "incrementSeconds": 1 } } }
{ "event": "opponent_move",        "data": { "x": 3, "y": 4, "moveNumber": 1 } }
{ "event": "opponent_pass",        "data": { "moveNumber": 2 } }
{ "event": "turn_update",          "data": { "matchId": "...", "moveNumber": 1, "isBlackTurn": false,
                                              "blackMainMs": 179000, "whiteMainMs": 180000 } }
{ "event": "game_over",            "data": { "reason": "W+R" } }
{ "event": "reconnect_match",      "data": { "matchId": "...", "color": "black", "boardSize": 9,
                                              "board": [0,1,2,...], "isBlackTurn": true,
                                              "moveNumber": 5, "blackMainMs": 170000, "whiteMainMs": 175000,
                                              "incrementSeconds": 1, "lastMoveCol": 3, "lastMoveRow": 4 } }
{ "event": "opponent_disconnected","data": { "reconnectWindowSeconds": 30 } }
{ "event": "opponent_reconnected", "data": {} }
{ "event": "error",                "data": { "message": "..." } }
```

---

## Navigation Flow

```
Bootstrap (MainMenu)
  └─ TryNavigate(target)
       ├─ IsReady         → NavigateTo(target)
       ├─ IsInitializing  → _waitingForAccount=true → OnAccountReady → NavigateTo
       ├─ HasLocalAccount → optimistic navigate (server down)
       └─ no account      → NavigateTo(Account, returnScene=target)
                                └─ onSuccess → NavigateTo(returnScene, back=MainMenu)

MainMenu → ChooseSize → MatchMaking → Size9/13/19 (game scene)
                                       back=ChooseSize (NOT MatchMaking)
MainMenu → MyPage → SelectingAvatar
MainMenu → Settings
MainMenu → WatchLive (chưa implement)

Game scene:
  - Online match: LockBack() khi Start, UnlockBack() khi EndGame/OnDestroy
  - Local/hotseat: không lock
  - BackButtonController dùng CanvasGroup (alpha+blocksRaycasts) để ẩn/hiện
```
