# GAME_DESIGN.md

## Luật cờ vây đã implement

### Luật cơ bản
- Board size: 9×9, 13×13, 19×19
- Komi: 6.5 (điểm bù cho trắng)
- Đen đi trước
- `MoveValidator.IsValidMove()` kiểm tra theo thứ tự:
  1. **Bounds** — nằm trong bàn
  2. **Occupied** — ô phải trống
  3. **Suicide** — đặt xuống rồi nhóm vẫn có liberty (kể cả sau khi bắt quân đối phương)
  4. **Ko** — board sau nước này không được trùng board trước đó

### Ko check
```
KoBoard = clone board TRƯỚC nước đi hiện tại
Sau mỗi nước đi: so sánh board mới với KoBoard
Pass → reset KoBoard = null
```

### Kết thúc ván
- **Double pass**: cả 2 pass liên tiếp → kết thúc (chưa implement tính điểm territory)
- **Resign**: gửi "resign" lên server → server broadcast `game_over` với `reason = "W+R"` hoặc `"B+R"`
- **Timeout**: đồng hồ = 0 → server broadcast `game_over` với `reason = "W+T"` hoặc `"B+T"`

### Chưa implement
- Tính điểm territory sau double pass (Japanese scoring)
- Đánh dấu quân chết (dead stone marking)

---

## Hệ thống thời gian — GoQuest Style

| Board size | Quỹ thời gian |
|-----------|--------------|
| 9×9       | 3 phút (180s) |
| 13×13     | 5 phút (300s) |
| 19×19     | 7 phút (420s) |

**Cơ chế:**
- Mỗi người có quỹ riêng, đồng hồ chạy ngược
- Sau mỗi nước đi (kể cả pass): trừ elapsed, cộng +1s
- Clamp về 0 trước khi cộng: `max(0, remaining - elapsed) + 1000ms`
- Hết giờ = thua ngay (không có byoyomi, không có extension)

**Client-side rendering:**
- Client đếm lùi smooth bằng `Update()` (mỗi frame)
- Sau mỗi nước: server gửi `turn_update` với giá trị chính xác → client sync lại
- Server là nguồn chân lý cho timeout — client chỉ hiển thị

---

## Hệ thống Account

### Tạo tài khoản
- Người dùng tự chọn username (3-15 ký tự, a-zA-Z0-9)
- Server tạo passcode 16 ký tự (format XXXX-XXXX-XXXX-XXXX), trả về 1 lần duy nhất
- Client lưu passcode vào SaveData
- Rating khởi đầu: 750

### Đăng nhập thiết bị mới
- Nhập passcode → server hash SHA-256 → tìm trong DB → trả profile
- Client lưu UserId + passcode vào SaveData

### Auto-login
- Mở app → đọc UserId từ SaveData → FetchProfile từ server
- Nếu 404: xóa UserId, yêu cầu tạo/login lại
- Nếu lỗi mạng: giữ UserId, cho navigate optimistic (có `HasLocalAccount`)

### Passcode
- Server chỉ lưu hash (SHA-256, hex 64 ký tự)
- Client cache plaintext trong SaveData
- Normalize khi hash: bỏ dấu gạch ngang, khoảng trắng, uppercase

---

## Hệ thống Avatar

- 30 avatar (avatarId 1-30) — đã có sẵn trong DB schema
- Mỗi `AvatarData` (ScriptableObject): `avatarId`, `smallAvatarSprite`, `largeAvatarSprite`, `nameCharText`, `conditionText`
- Avatar mặc định khi tạo tài khoản: id=1
- Thay đổi avatar: ghi local ngay lập tức → push lên server background (`PUT /api/account/{userId}/avatar`)
- Restore khi mở app: đọc `SaveData.avatarId` → lookup `AvatarRegistry` → hiển thị ngay, không chờ server

---

## Scenes và UI

### `MainMenu`
- Bootstrap scene (index 0)
- Nút: Play (→ ChooseSize), My Page, Watch Live, Settings
- Tất cả nút đều qua `TryNavigate()` — kiểm tra account trước khi cho đi

### `Account`
- Vào khi người dùng chưa có account
- 2 mode toggle: "Already have" (nhập passcode) / "Create new" (nhập tên)
- Sau thành công → `GameSession.AccountReturnScene`

### `ChooseSize`
- 3 nút: 9×9, 13×13, 19×19
- Set `GameSession.SelectedSize` → NavigateTo(MatchMaking)

### `MatchMaking`
- Hiển thị "Match Making..."
- Auto join queue khi Start, LeaveQueue khi OnDestroy
- Nhận `OnMatchFound` → set `GameSession.CurrentMatch` → NavigateTo(Size9/13/19, back=ChooseSize)

### `Size9` / `Size13` / `Size19` (Game Scenes)
- `GoBoardView`: vẽ lưới, star points (hoshi), click → (col, row)
- `GameManager`: xử lý move, pass, resign, reconnect
- `UIController`: turn text, capture count, timer, game over panel, buttons
- Online match: back button ẩn (LockBack), hiện lại khi game over
- Local hotseat: back button luôn hiện

### `MyPage`
- Avatar hiện tại (AvatarButton) + Preview Panel khi tap
- Username, ELO (format: <1000 → số nguyên, ≥1000 → "1.5K")
- Nút "All Avatars" → SelectingAvatar

### `SelectingAvatar`
- Grid AvatarButton, mỗi cái kéo 1 AvatarData SO
- Tap → ConfirmPanel (large sprite + name + condition)
- Confirm → AccountManager.SetCurrentAvatar → push server

### `Settings`
- Hiển thị Passcode (copy button)
- Audio sliders: Music Volume, SFX Volume (lưu vào SaveData)
- Placeholder cho board color, stone style, music (disabled, "Sắp có")

### `WatchLive`
- Chưa implement

---

## Multiplayer Flow

### Matchmaking
```
Client A: JoinQueue(9) → Server queue
Client B: JoinQueue(9) → Server ghép A+B (FIFO, cùng board size)
Server: Random assign black/white
Server: Gửi match_found cho cả 2 (kèm time config)
Client: NavigateTo(Size9, back=ChooseSize)
GameManager.Start(): LockBack, init timer từ match.time
```

### Gameplay Online
```
Người đi: click → HandleIntersectionClicked
  → Kiểm tra myColor == currentTurn
  → MoveValidator.IsValidMove (client-side)
  → ApplyMove (cập nhật local board + view)
  → NetworkManager.SendMove(x, y, moveNumber)
  
Server: nhận send_move
  → Validate lại (lock)
  → Cập nhật ServerGameState
  → MatchRepository.SaveMoveAsync
  → BroadcastTurnUpdate (clock sync)
  → Relay "opponent_move" cho client kia

Client kia: OnOpponentMove
  → Validate lại (phòng desync)
  → ApplyMove
```

### Reconnect (30s grace window)
```
Client mất kết nối → Server: StartReconnectWindow(30s)
  → Pause timer
  → Notify đối thủ: "opponent_disconnected"
  → Hẹn giờ 30s

Client mở lại app → Connect() → Server nhận kết nối mới
  → FindMatchIdByUser → phát hiện đang có trận
  → HandleReconnect:
      - Hủy ReconnectCts
      - Cập nhật connId trong room
      - Resume timer
      - Gửi "reconnect_match" kèm full board state (flat array + timers)
      - Notify đối thủ: "opponent_reconnected"

Client nhận "reconnect_match":
  - Nếu ở MainMenu (app restart): MainMenuController → NavigateTo game scene
  - Nếu đang ở game scene (WS drop): GameManager.HandleReconnectFromNetwork → InitFromReconnect
  → Rebuild board từ flat array, restore timers, mark last move
```
