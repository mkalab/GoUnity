# CURRENT_STATE.md

## Trạng thái hiện tại (tại thời điểm tài liệu này được tạo)

---

## ✅ Đang hoạt động

- Tạo account bằng username tự chọn → server trả passcode
- Auto-login khi mở app (FetchProfile bằng UserId đã lưu)
- Login thiết bị mới bằng passcode
- Matchmaking 9×9 / 13×13 / 19×19
- Chơi online: đặt quân, pass, resign
- Timer GoQuest-style (server-authoritative)
- Reconnect 30s grace window
- Avatar: chọn, lưu local (SaveData), lưu server (DB)
- Navigation: back stack, swipe cạnh, system back
- MyPage: username, ELO, avatar
- Settings: passcode display, audio sliders
- Audio foundation: pool SFX, fade music, channel pattern

---

## 🐛 Bug đã biết, chưa fix

### 🔴 Bug 1 — Resign hiển thị sai kết quả
**File:** `GameManager.cs`, `NetworkManager.cs`

```csharp
// NetworkManager.OnGameOver là Action<string> — chỉ truyền reason
// GoWebSocketHandler gửi: { reason: "W+R" }
// Nhưng nếu server gửi reason = "resign" (thay vì format "W+R")
// thì game over panel hiện chữ "resign" thay vì "W+R"/"B+R"
```

**Nguyên nhân:** Cần verify server thực sự gửi `"W+R"` / `"B+R"` (không phải `"resign"`) trong `EndMatch()`. Kiểm tra `GoWebSocketHandler.HandleResign()`.

**Fix:** Đã có `string result = resignerIsBlack ? "W+R" : "B+R"` trong `HandleResign`. Xác nhận lại `EndMatch` gửi đúng `reason = result`.

---

### 🟠 Bug 2 — `boardSize` lệch giữa `GameManager` và `GoBoardView`
**File:** `GameManager.cs`, `GoBoardView.cs`

```csharp
// GameManager.Start() đọc boardSize từ GameSession.CurrentMatch.boardSize ✓
// GoBoardView.boardSize là Inspector field riêng — không tự đồng bộ
// Nếu Inspector set 9 nhưng match là 19 → lưới vẽ sai, click tọa độ sai
```

**Fix cần làm:**
```csharp
// Trong GameManager.Start(), sau khi xác định boardSize:
boardView.SetBoardSize(boardSize); // thêm public method này vào GoBoardView
// Gọi trước InitNewGame() để CalculateGrid() dùng đúng size
```

**`GoBoardView` cần thêm:**
```csharp
public void SetBoardSize(int size) {
    boardSize = size;
    // Nếu đã initialized: CalculateGrid() lại
}
```

---

### 🟠 Bug 3 — `GoBoardView.isBlackTurn` là dead field
**File:** `GoBoardView.cs`

Field `isBlackTurn` trong `GoBoardView` không bao giờ được cập nhật từ `GameManager`. `ClearAllStones()` reset về `true` nhưng không ai đọc field này ngoại trừ property `IsBlackTurn` public.

**Fix:** Xóa field và property này khỏi `GoBoardView` — `GameManager` giữ state lượt chơi, không cần View biết.

---

### ⚪ Bug 4 — `AvatarRegistry` vẫn là MonoBehaviour trong khi `AvatarData` đã là ScriptableObject

Trong code hiện tại:
- `AvatarData` đã chuyển thành SO (`[CreateAssetMenu]`)
- `AvatarRegistry` vẫn là `MonoBehaviour` với `List<AvatarData>` — hoạt động được vì Unity cho phép reference SO trong Inspector của MonoBehaviour

**Không cần sửa** — nhưng cần biết để setup đúng: trong Inspector của `AvatarRegistry`, các entry trong list là **reference đến AvatarData asset files**, không phải inline data.

---

## 📋 File inventory

### Unity Client

| File | Trạng thái | Ghi chú |
|------|-----------|---------|
| `AccountManager.cs` | ✅ | Dùng PlayerPrefs trực tiếp, CẦN migrate sang SaveManager |
| `SaveManager.cs` | ✅ | Đã có migration từ legacy keys |
| `ServerConfig.cs` | ✅ | MonoBehaviour singleton |
| `NavigationManager.cs` | ✅ | HandleSceneLoaded không gọi UnlockBack |
| `EdgeSwipeBackHandler.cs` | ✅ | |
| `BackButtonController.cs` | ✅ | Dùng CanvasGroup |
| `NetworkManager.cs` | ✅ | IsConnected là tracked bool field |
| `MainThread.cs` | ✅ | |
| `GameManager.cs` | ⚠️ | Bug #2 (boardSize), pending bug #1 verify |
| `GoBoardView.cs` | ⚠️ | Bug #2 (boardSize), Bug #3 (dead field) |
| `BoardState.cs` | ✅ | |
| `MoveValidator.cs` | ✅ | |
| `GameHistory.cs` | ✅ | |
| `GameState.cs` | ✅ | |
| `UIController.cs` | ✅ | Timer display GoQuest-style |
| `AvatarData.cs` | ✅ | ScriptableObject |
| `AvatarRegistry.cs` | ✅ | MonoBehaviour, list SO references |
| `AvatarButton.cs` | ✅ | |
| `AccountSceneController.cs` | ✅ | |
| `UIControllerMyPageScene.cs` | ✅ | Subscribe OnAccountReady để update khi profile load |
| `UIControllerSelectingAvatarScene.cs` | ✅ | |
| `SettingsController.cs` | ✅ | |
| `MainMenuController.cs` | ✅ | TryNavigate phân biệt 4 cases |
| `MatchMakingUIController.cs` | ✅ | Dùng SceneHelper |
| `ChooseSizeController.cs` | ✅ | |
| `AudioManager.cs` | ✅ | Pool fix, channel-based |
| `AudioSettingsController.cs` | ✅ | Dùng SaveManager |
| `SoundData.cs` | ✅ | Fix Random conflict |
| `SoundEventChannel.cs` | ✅ | |
| `SceneHelper.cs` | ✅ | Static utility |
| `GameSession.cs` | ✅ | Static holder: CurrentMatch, SelectedSize, PendingReconnect, AccountReturnScene |
| `CircularLoading.cs` | ✅ | |
| `OnScreenDebugLog.cs` | ✅ | Xóa trước release |

**Chú ý:** `AccountManager.cs` trong codebase vẫn dùng `PlayerPrefs` trực tiếp. Phiên bản đã được refactor sang `SaveManager` có trong lịch sử chat nhưng cần verify file thực tế trên máy.

---

### Backend

| File | Trạng thái | Ghi chú |
|------|-----------|---------|
| `Program.cs` | ✅ | Đăng ký MatchRepository |
| `GoWebSocketHandler.cs` | ✅ | Dùng MatchRepository, không viết SQL trực tiếp |
| `AccountController.cs` | ✅ | `[FromBody]` đã thêm, fix 415 error |
| `UserService.cs` | ✅ | CreateAsync nhận username, fix FormatCode (16 ký tự) |
| `MatchmakingService.cs` | ✅ | |
| `GameStateService.cs` | ✅ | Không có byoyomi fields |
| `MatchRepository.cs` | ✅ | Mới thêm |
| `Database.cs` | ✅ | |
| `Models.cs` | ✅ | `PlayerDto` có `AvatarId`, `CreateAccountRequest` có `Username` |

---

## ⚙️ Setup cần làm trong Unity Editor

### Bootstrap GameObject — component order
```
1. SaveManager
2. ServerConfig         (field: host = "192.168.1.61:5156")
3. AccountManager       (field: defaultAvatarData)
4. NetworkManager
5. MainThread
6. AvatarRegistry       (field: _avatars = [list AvatarData SO assets])
7. AudioManager         (field: musicSource, sfxChannel, musicChannel, poolSize=10)
8. NavigationManager
9. EdgeSwipeBackHandler
```

### AudioMixer setup
- Tạo AudioMixer asset → expose 2 parameters: `"MusicVolume"`, `"SFXVolume"`
- Gán vào `AudioSettingsController.mixer`
- Tạo AudioMixerGroup "Music", "SFX" → gán vào SoundData assets

### ScriptableObject assets cần tạo
```
Assets/Audio/
  SoundData_StonePlaced.asset     (clips: tiếng đặt quân, mixerGroup: SFX)
  SoundData_BGMusic_MainMenu.asset
  SoundData_BGMusic_GameScene.asset
  SFXChannel.asset                (SoundEventChannel)
  MusicChannel.asset              (SoundEventChannel)

Assets/Avatars/
  AvatarData_1_Default.asset
  AvatarData_2_xxx.asset
  ...
```

### Scene — Inspector assignments
| Scene | Component | Field cần gán |
|-------|-----------|--------------|
| Game scenes | `GoBoardView` | `sfxChannel` = SFXChannel.asset, `stonePlacedSound` = SoundData_StonePlaced.asset |
| Settings | `AudioSettingsController` | `mixer` = AudioMixer asset |
| Settings | Music Slider | `onValueChanged` → `SetMusicVolume` (Dynamic float) |
| Settings | SFX Slider | `onValueChanged` → `SetSFXVolume` (Dynamic float) |

---

## 🗄️ Database — trạng thái schema

Schema đã được migrate (bỏ byoyomi, thêm increment_seconds):
```sql
-- matches: có increment_seconds, không có byoyomi_seconds/byoyomi_periods
-- moves: không có black_periods_left/white_periods_left
-- match_queue: có increment_seconds, không có byoyomi columns
```

Nếu DB chưa migrate, chạy script trong lịch sử chat (migration SQL section).

---

## 🔗 Endpoint REST hiện có

| Method | Path | Chức năng |
|--------|------|-----------|
| POST | `/api/account/create` | Tạo account (body: `{username}`) |
| GET | `/api/account/{userId}` | Lấy profile |
| POST | `/api/account/{userId}/recovery-code` | Tạo passcode mới |
| POST | `/api/account/recover` | Login bằng passcode |
| PUT | `/api/account/{userId}/avatar` | Cập nhật avatar (body: `{avatarId}`) |

WebSocket: `ws://{host}/ws/game?userId={userId}`
