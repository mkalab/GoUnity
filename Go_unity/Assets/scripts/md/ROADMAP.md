# ROADMAP.md

## ✅ Đã hoàn thành

### Core Go Logic
- `BoardState`: grid, group/liberty flood fill, ContentEquals (ko check)
- `MoveValidator`: bounds, occupied, suicide, ko, SimulateMove, GetCapturedGroups
- `GameHistory`: push/pop stack, export SGF FF[4]
- `GameState` + `MoveRecord`: snapshot đầy đủ để Undo

### Client Infrastructure
- `NavigationManager`: back stack, LockBack/UnlockBack, OnBackLockChanged event
- `EdgeSwipeBackHandler`: system back (Android Escape) + iOS swipe cạnh trái
- `BackButtonController`: CanvasGroup show/hide theo lock state
- `SaveManager`: single JSON blob, migration từ legacy PlayerPrefs keys
- `ServerConfig`: centralized host config
- `SceneHelper`: centralized BoardSize ↔ SceneId mapping
- `MainThread`: cross-thread dispatcher cho WebSocket callbacks
- `OnScreenDebugLog`: debug overlay cho device builds

### Account System
- `AccountManager`: create (username) / recover (passcode) / auto-login
- `AccountSceneController`: UI 2-mode (create/recover)
- `SettingsController`: hiển thị passcode + audio settings
- Passcode flow: SHA-256 hash server-side, plaintext cache client-side

### Avatar System
- `AvatarData` ScriptableObject
- `AvatarRegistry` MonoBehaviour (Bootstrap singleton)
- `AvatarButton` component
- `UIControllerSelectingAvatarScene` + `UIControllerMyPageScene`
- Persistence: `SaveData.avatarId` (local cache) + `PUT /api/account/{id}/avatar` (server)

### Matchmaking
- `MatchmakingService`: in-memory queue, FIFO same board-size pairing
- `GoWebSocketHandler.HandleJoinQueue`: random color assignment
- `MatchMakingUIController`: join/leave queue, navigate khi match found

### Online Gameplay
- `GameManager`: dual-mode (local hotseat / online)
- Server-authoritative: GoWebSocketHandler validate moves (lock)
- Move relay: send_move / opponent_move
- Pass relay: pass / opponent_pass
- Resign: client gửi → server broadcast game_over cho cả 2
- Timer: GoQuest-style (fixed pool + 1s increment, clamp before add)
- Timer sync: turn_update sau mỗi nước
- Timeout: server-side Task.Delay, guard `TimerCts != firedCts`

### Reconnect System
- 30s grace window khi mất kết nối
- `StartReconnectWindow`: pause timer, notify đối thủ, hẹn giờ resign
- `HandleReconnect`: restore connId, resume timer, gửi full board state
- Client: 2 paths (app restart → MainMenu → navigate; WS drop → in-place restore)
- `InitFromReconnect`: rebuild board từ flat array + `PlaceStoneRestore`

### Backend Infrastructure
- `GoWebSocketHandler` refactored: tách SQL ra `MatchRepository`
- `GameStateService`: in-memory game state management
- `MatchRepository`: CreateMatch, SaveMove, SavePass, FinishMatch
- `UserService`: create (custom username), getById, validate, recovery code, avatar update
- DB schema: matches, moves với `increment_seconds` (đã migrate từ byoyomi)

### Audio Foundation
- `SoundData` ScriptableObject (clips[], volume, pitchRange, loop, mixerGroup)
- `SoundEventChannel` ScriptableObject (event channel pattern)
- `AudioManager`: pool 10 AudioSource, fade music, subscribe channels
- `AudioSettingsController`: linear→dB conversion, load/save qua SaveManager
- `GoBoardView.PlaceStone`: raise sfxChannel event

---

## 🔴 Tiếp theo — Bắt buộc (game chưa playable đầy đủ)

### A. Tính điểm sau Double Pass
Hiện tại double pass chỉ kết thúc ván, không tính điểm.

**Giai đoạn 1:**
- UI đánh dấu quân chết (tap để toggle dead/alive)
- Hiển thị vùng lãnh thổ (tô màu)

**Giai đoạn 2:**
- Thuật toán territory scoring (Japanese rules: liberties + prisoners)

**Giai đoạn 3:**
- Đồng bộ qua server: cả 2 client phải agree về dead stones trước khi tính

### B. Màn hình kết quả ván đấu
Sau khi game_over:
- Hiển thị kết quả đầy đủ: `B+6.5`, `W+R`, `W+T`
- Thay đổi ELO: `+15 / -12`
- Nút "Play again" (join queue lại) và "Back to menu"

### C. Hệ thống ELO / Rating
- Tính ELO sau mỗi ván (Elo formula)
- Update `users.rating`, `wins`, `losses`
- Insert `rating_history`
- Backend: sau `FinishMatchAsync`, tính và ghi ELO ngay

---

## 🟠 Quan trọng — Hoàn thiện như GoQuest

### D. WatchLive Scene
- Server: API `GET /api/matches/live` trả danh sách ván đang active
- Client subscribe spectate mode (nhận moves, không gửi)
- UI read-only: không bắt click bàn cờ, back button tự do

### E. Review ván đã chơi (SGF Playback)
- `GET /api/account/{userId}/matches` — lịch sử ván
- `GET /api/matches/{matchId}/moves` — danh sách nước đi
- Client rebuild board từng nước: Previous / Next / Jump
- Dùng lại `GoBoardView` + `GameHistory.Moves`

### F. Đổi username
- `PUT /api/account/{userId}/username` + validation (unique, length)
- UI trong MyPage hoặc Settings

### G. Profile Stats đầy đủ (MyPage)
- Hiển thị: Win / Loss / Draw / Win Rate
- Biểu đồ ELO theo thời gian (sau D, E làm xong)

---

## 🟡 Hoàn thiện UX

### H. Board & Stone Customization (Settings)
- Màu bàn cờ (đã có placeholder "Sắp có" trong SettingsController)
- Theme quân cờ
- Âm thanh đặt quân (đã có SFX channel, cần thêm SoundData assets)
- Nhạc nền per-scene (cần tạo MusicChannel, SoundData assets)

### I. Leaderboard
- `GET /api/leaderboard?limit=50`
- Scene hoặc tab trong MainMenu

### J. Toast Notifications
- "Đối thủ đã reconnect"
- "Đang chờ đối thủ... Xs"
- Rating change animation sau ván

---

## ⚪ Dài hạn

### K. KataGo AI Review
- Schema đã có bảng `katago_analysis`
- Tích hợp KataGo engine phân tích ván đấu

### L. Rating-based Matchmaking
- Ghép theo rating range thay vì FIFO thuần
- Schema match_queue đã có `rating_min`, `rating_max` (chưa dùng)

### M. Push Notifications
- Thông báo khi có đối thủ (mobile background)

---

## Thứ tự đề xuất

```
C (ELO backend) → B (Result screen) → A (Scoring) → D (WatchLive)
→ E (Review) → F (Username) → G (Stats) → H (Customization) → I (Leaderboard)
```

Lý do C trước B: màn hình kết quả cần hiển thị ELO change, nên backend phải tính ELO trước.
