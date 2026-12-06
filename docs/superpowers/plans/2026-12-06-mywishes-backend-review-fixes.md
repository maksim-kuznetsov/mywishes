# MyWishes — Backend review-remediation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Устранить High/Medium-дефекты backend, найденные ревью, и закрыть ключевые пробелы тестов.

**Architecture:** Minimal API с feature-фолдерами (`Features/*`), EF Core + PostgreSQL, ASP.NET Core Identity (cookie + antiforgery), FluentValidation на входных DTO. Маскировка броней от владельца реализуется в слое маппингов по флагу `HideReservationsFromOwner`.

**Tech Stack:** .NET 10, ASP.NET Core Minimal API, EF Core 10 + Npgsql, FluentValidation, xUnit + `WebApplicationFactory` + Testcontainers (Postgres).

**Spec:** `docs/superpowers/specs/2026-12-06-mywishes-review-fixes-design.md`

## Global Constraints

- Тесты: `dotnet test MyWishes.slnx`; целевые — фильтром `--filter`.
- Окружение тест-фабрики — `Development` (`MyWishesApiFactory`).
- `numeric(12,2)` для `Price` → максимум `9_999_999_999.99m`.
- Гость видит занятость, но никогда — имя/заметку дарителя.
- При `HideReservationsFromOwner=true` owner-ответы: `isReserved=false`, `reservedCount=0`; имена не отдаются никогда.
- Rate limiter выключен в `Development`.
- Сообщения об ошибках API — формат `{ error: { code, message, fields? } }` (`ApiError`).

## Review Focus

- `ImageUrl` относительный (`/uploads/...`) не должен отклоняться валидатором схемы.
- Пустой/`null` `ItemIds` в reorder не должен ломать индексацию.
- `url` со схемой `javascript:`/`data:` должен отвергаться (400).
- Уникальность `ManageToken` — не должна превращаться в ложный 409.
- При `hide=true` PUT/PATCH/GET не должны утечь брони через любой owner-DTO.

---

### Task 1: Harden item input validation (URL scheme + price bound)

**Files:**
- Modify: `src/MyWishes.Api/Features/Wishlists/WishlistValidators.cs`
- Test: `tests/MyWishes.Api.Tests/ItemValidationTests.cs`

**Interfaces:**
- Consumes: `CreateWishItemRequest`, `UpdateWishItemRequest` (existing records).
- Produces: nothing new (validator rules only).

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public async Task Javascript_url_is_rejected()
{
    var seed = await SeedAsync(); // owner + list (см. вспомогательный метод в файле)
    var res = await seed.Owner.PostJsonAsync($"/api/wishlists/{seed.ListId}/items",
        Item("Evil", url: "javascript:alert(1)"));
    Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
}

[Fact] public async Task Relative_image_url_is_accepted()
{
    var seed = await SeedAsync();
    var res = await seed.Owner.PostJsonAsync($"/api/wishlists/{seed.ListId}/items",
        Item("Ok", imageUrl: "/uploads/2026/12/x.png"));
    Assert.Equal(HttpStatusCode.Created, res.StatusCode);
}

[Fact] public async Task Price_above_numeric_12_2_is_rejected()
{
    var seed = await SeedAsync();
    var res = await seed.Owner.PostJsonAsync($"/api/wishlists/{seed.ListId}/items",
        Item("Pricey", price: 10_000_000_000m));
    Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
}
```

- [ ] **Step 2: Run tests, verify they fail**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ItemValidationTests"`
Expected: FAIL (javascript URL returns 201 / price returns 500).

- [ ] **Step 3: Implement validator rules**

In `WishlistValidators.cs`: add helpers `IsAbsoluteHttpUrl(string?)` and `IsHttpOrRelativePath(string?)` (use `Uri.TryCreate(value, UriKind.Absolute, out var u)` and check `u.Scheme` is `http`/`https`; relative branch: `Uri.TryCreate(value, UriKind.Relative, out _)` and `value.StartsWith("/")`). To both `CreateWishItemRequestValidator` and `UpdateWishItemRequestValidator` add:
`.RuleFor(x => x.Url).Must(IsAbsoluteHttpUrl).When(x => !string.IsNullOrWhiteSpace(x.Url)).WithMessage("Url must be an absolute http(s) URL.");`
`.RuleFor(x => x.ImageUrl).Must(IsHttpOrRelativePath).When(x => !string.IsNullOrWhiteSpace(x.ImageUrl)).WithMessage("ImageUrl must be an http(s) URL or a relative path.");`
`.RuleFor(x => x.Price).LessThanOrEqualTo(9_999_999_999.99m).When(x => x.Price.HasValue);`

- [ ] **Step 4: Run tests, verify pass**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ItemValidationTests"`
Expected: PASS. Then full `dotnet test MyWishes.slnx` — PASS.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Features/Wishlists/WishlistValidators.cs tests/MyWishes.Api.Tests/ItemValidationTests.cs
git commit -m "fix(wishlists): validate URL schemes and cap item price"
```

---

### Task 2: Reorder — uniqueness, ownership, deterministic order

**Files:**
- Modify: `src/MyWishes.Api/Features/Wishlists/WishlistValidators.cs` (`ReorderItemsRequestValidator`)
- Modify: `src/MyWishes.Api/Features/Wishlists/WishlistEndpoints.cs:210-240` (`ReorderAsync`)
- Test: `tests/MyWishes.Api.Tests/ReorderTests.cs`

**Interfaces:**
- Consumes: `ReorderItemsRequest(IReadOnlyList<Guid> ItemIds)`, `FindOwnedAsync`.
- Produces: unchanged endpoint contract; 400 on duplicates/unknown ids.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public async Task Duplicate_ids_are_rejected()
{
    // создать 2 item'а, отправить itemIds = [a, a] → 400 validation_failed
}
[Fact] public async Task Foreign_id_is_rejected()
{
    // itemIds = [itemA, Guid.NewGuid()] → 400
}
[Fact] public async Task Order_is_applied_and_deterministic()
{
    // 3 item'а; отправить [c, a, b]; GET /items → SortOrder 0,1,2 и порядок c,a,b
}
```

- [ ] **Step 2: Run, verify fail** — `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ReorderTests"` → FAIL.

- [ ] **Step 3: Implement**

Validator: `RuleFor(x => x.ItemIds).NotEmpty();` and `.Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("ItemIds must be unique.");`
Endpoint `ReorderAsync`: после загрузки `wishlist` проверить, что `request.ItemIds.All(id => wishlist.Items.Any(i => i.Id == id))`, иначе `ApiError.Of(400,"validation_failed","Unknown item id.")`; затем перенумеровать: requested по индексу (0..n-1), оставшиеся — в текущем порядке (`item.SortOrder`), присваивая `SortOrder` последовательно.

- [ ] **Step 4: Run, verify pass.** `dotnet test MyWishes.slnx` → PASS.

- [ ] **Step 5: Commit** — `git commit -m "fix(wishlists): validate reorder ids and renumber deterministically"`

---

### Task 3: Mask reservations from owner by flag (HideReservationsFromOwner = true)

**Files:**
- Modify: `src/MyWishes.Api/Features/Wishlists/WishlistMappings.cs`
- Modify: `src/MyWishes.Api/Features/Wishlists/WishlistEndpoints.cs` (`ListAsync`, `CreateAsync`, `GetAsync`, `ListItemsAsync`, `CreateItemAsync`, `ReorderAsync`)
- Modify: `src/MyWishes.Api/Features/Wishlists/WishItemEndpoints.cs` (`UpdateAsync` call site)
- Modify: `docs/DESIGN.md` §3 rule 2
- Test: `tests/MyWishes.Api.Tests/SurpriseProtectionTests.cs` (new), update `tests/MyWishes.Api.Tests/ReservationEndpointsTests.cs:119-140`

**Interfaces:**
- Produces: `WishItemResponse ToResponse(this WishItem item, bool hideReservations)` (replaces single-arg `ToResponse`); `WishlistDetailResponse ToDetail(this Wishlist wishlist)` uses `wishlist.HideReservationsFromOwner`; `ListAsync` projection uses the flag.
- Consumes: `Wishlist.HideReservationsFromOwner`.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public async Task Owner_does_not_see_reservations_when_hidden()
{
    // list создан с hide=true (дефолт); гость резервирует item;
    // GET /api/wishlists/{id} → reservedCount == 0 и item.isReserved == false
    // GET /api/wishlists → candidate.reservedCount == 0
}
[Fact] public async Task Owner_sees_count_but_never_name_when_visible()
{
    // list обновлён hide=false; резерв; reservedCount==1 и isReserved==true;
    // тело ответов не содержит имени/заметки дарителя
}
```

- [ ] **Step 2: Run, verify fail** — filter `SurpriseProtectionTests` → FAIL.

- [ ] **Step 3: Implement masking**

`ToResponse(item, hideReservations)` → `IsReserved = !hideReservations && item.Reservation is not null`.
`ToSummary(wishlist)` → `ReservedCount = wishlist.HideReservationsFromOwner ? 0 : wishlist.Items.Count(i => i.Reservation != null)`.
`ToDetail(wishlist)` → same for `ReservedCount`, items via `ToResponse(item, wishlist.HideReservationsFromOwner)`.
`WishlistEndpoints.ListAsync` projection → `hide ? 0 : count`; `ListItemsAsync`, `CreateItemAsync`, `ReorderAsync` → `item.ToResponse(hide)` (load the list's flag where needed).
`WishItemEndpoints.UpdateAsync` → `item.ToResponse(item.Wishlist!.HideReservationsFromOwner)`.
`DESIGN.md §3` rule 2 → «При `HideReservationsFromOwner=true` владелец не видит броней вовсе; при `false` видит только количество. Имя/заметка не отдаются никогда.»

- [ ] **Step 4: Run, verify pass.** Existing tests that assert owner counts must be updated to set `hideReservationsFromOwner=false` first. `dotnet test MyWishes.slnx` → PASS.

- [ ] **Step 5: Commit** — `git commit -m "feat(surprise): honour HideReservationsFromOwner in owner responses"`

---

### Task 4: Load Reservation for PUT item response

**Files:**
- Modify: `src/MyWishes.Api/Features/Wishlists/WishItemEndpoints.cs:63-66` (`FindOwnedAsync`)
- Test: `tests/MyWishes.Api.Tests/WishItemEndpointsTests.cs` (new)

**Interfaces:** Consumes `ToResponse(item, hide)` from Task 3.

- [ ] **Step 1: Write failing test**

```csharp
[Fact] public async Task Put_returns_real_isReserved_when_not_hidden()
{
    // hide=false; гость резервирует; PUT item → ответ isReserved == true
}
[Fact] public async Task Put_returns_masked_isReserved_when_hidden()
{
    // hide=true; резерв; PUT item → ответ isReserved == false
}
[Fact] public async Task Stranger_cannot_update_or_delete_item()
{
    // чужой PUT/DELETE /api/items/{id} → 404
}
```

- [ ] **Step 2: Run, verify fail.** filter `WishItemEndpointsTests`.

- [ ] **Step 3: Implement** — add `.Include(item => item.Reservation)` to `FindOwnedAsync`.

- [ ] **Step 4: Run, verify pass.**

- [ ] **Step 5: Commit** — `git commit -m "fix(wishlists): include reservation in item update response"`

---

### Task 5: Narrow reservation-insert race handling + logging

**Files:**
- Modify: `src/MyWishes.Api/Features/Reservations/ReservationEndpoints.cs:70-78`
- Test: `tests/MyWishes.Api.Tests/ReservationEndpointsTests.cs` (predicate unit test) or a new `ReservationRaceTests.cs`

**Interfaces:**
- Produces: `static bool ReservationEndpoints.IsDuplicateReservationViolation(DbUpdateException ex)` (internal, visible to tests via `InternalsVisibleTo` or made `public`).

- [ ] **Step 1: Write failing test**

```csharp
[Fact] public void Duplicate_key_sqlstate_23505_is_recognised()
{
    var pg = new Npgsql.PostgresException("dup","ERROR","ERROR","23505");
    Assert.True(ReservationEndpoints.IsDuplicateReservationViolation(new DbUpdateException("x", pg)));
}
[Fact] public void Other_db_error_is_not_duplicate()
{
    var pg = new Npgsql.PostgresException("fk","ERROR","ERROR","23503");
    Assert.False(ReservationEndpoints.IsDuplicateReservationViolation(new DbUpdateException("x", pg)));
}
```

- [ ] **Step 2: Run, verify fail** (method missing).

- [ ] **Step 3: Implement** — predicate checks `ex.InnerException is Npgsql.PostgresException { SqlState: "23505" }`; `catch (DbUpdateException ex) when (IsDuplicateReservationViolation(ex))` → 409; a separate `catch (DbUpdateException ex)` logs `ILogger<Program>` error and rethrows. Add `ILogger<Program> logger` parameter.

- [ ] **Step 4: Run, verify pass.**

- [ ] **Step 5: Commit** — `git commit -m "fix(reservations): only map unique-violation to 409, log the rest"`

---

### Task 6: Password policy in registration validator + auth flow tests

**Files:**
- Modify: `src/MyWishes.Api/Features/Auth/AuthValidators.cs`
- Test: `tests/MyWishes.Api.Tests/AuthEndpointTests.cs` (extend)

**Interfaces:** Consumes `RegisterRequest`.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public async Task Register_rejects_password_without_digit()
{
    // "abcdefgh" → 400 validation_failed, fields has "password"
}
[Fact] public async Task Register_login_me_roundtrip()
{
    // register "GoodPass1!" → 201; login → 200; GET /me → 200 c email
}
[Fact] public async Task Login_with_wrong_password_returns_401() { /* ... */ }
[Fact] public async Task Register_duplicate_email_returns_email_taken() { /* ... */ }
```

Note: `AuthEndpointTests` currently uses bare `WebApplicationFactory<Program>`; switch it to `MyWishesApiFactory` + `CreateApiClient()`/`TestClientExtensions` so it has DB and CSRF helpers.

- [ ] **Step 2: Run, verify fail.**

- [ ] **Step 3: Implement** — add to `RegisterRequestValidator`:
`.Matches("[0-9]")`, `.Matches("[a-z]")`, `.Matches("[A-Z]")`, `.Matches(@"[^a-zA-Z0-9]")` (each `.WithMessage(...)`).

- [ ] **Step 4: Run, verify pass.**

- [ ] **Step 5: Commit** — `git commit -m "fix(auth): mirror Identity password policy in validator; add auth flow tests"`

---

### Task 7: Rate limiting for login/register/uploads (dev-gated)

**Files:**
- Modify: `src/MyWishes.Api/Program.cs` (`AddRateLimiter`, `AddPolicy`)
- Modify: `src/MyWishes.Api/Features/Auth/AuthEndpoints.cs` (login/register)
- Modify: `src/MyWishes.Api/Features/Uploads/UploadEndpoints.cs` (group)
- Test: manual (dev-gated) + a policy-registration unit assertion where feasible.

**Interfaces:** Consumes `builder.Environment.IsDevelopment()`.

- [ ] **Step 1: Baseline check** — `dotnet test MyWishes.slnx` passes before change.

- [ ] **Step 2: Implement** — in `AddRateLimiter`, add policies `auth` and `uploads` with limits `var limit = builder.Environment.IsDevelopment() ? int.MaxValue : 10;` (auth) / `20` (uploads). Keep policy `public`. Apply `RequireRateLimiting("auth")` to `POST /api/auth/login` and `/register` only; `RequireRateLimiting("uploads")` to the `/api/uploads` group.

- [ ] **Step 3: Verify** — `dotnet test MyWishes.slnx` still PASS (limiter effectively off in Development, so no 429 flakiness). Manually confirm mapping by inspecting `/api/auth/login` metadata in a quick integration check.

- [ ] **Step 4: Commit** — `git commit -m "feat(security): rate-limit login/register/uploads outside Development"`

---

### Task 8: Forwarded headers + HTTPS hardening (outside Development)

**Files:** Modify `src/MyWishes.Api/Program.cs`.

- [ ] **Step 1: Implement** — `app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto })` before `UseRateLimiter`/auth; `if (!app.Environment.IsDevelopment()) { app.UseHttpsRedirection(); app.UseHsts(); }`.

- [ ] **Step 2: Verify** — `dotnet test MyWishes.slnx` PASS (Development unaffected). Inspect that e2e still targets `http://localhost:5000`.

- [ ] **Step 3: Commit** — `git commit -m "feat(security): honour forwarded proto and enable HSTS outside Development"`

---

### Task 9: Mask manage-token in request logs

**Files:**
- Modify: `src/MyWishes.Api/Program.cs` (`UseSerilogRequestLogging`)
- Test: `tests/MyWishes.Api.Tests/LogMaskingTests.cs`

**Interfaces:** Produces `static string Program.MaskRequestPath(PathString path)` (internal/public).

- [ ] **Step 1: Write failing test**

```csharp
[Theory]
[InlineData("/api/public/reservations/abc123", "/api/public/reservations/***")]
[InlineData("/api/wishlists/1", "/api/wishlists/1")]
public void Mask_hides_reservation_token(string input, string expected) =>
    Assert.Equal(expected, Program.MaskRequestPath(new PathString(input)));
```

- [ ] **Step 2: Run, verify fail.**

- [ ] **Step 3: Implement** — `MaskRequestPath` replaces the segment after `/api/public/reservations/` with `***`; in `UseSerilogRequestLogging`, set a `MessageTemplate` without `{RequestPath}` and `EnrichDiagnosticContext = (d, http) => d.Set("Path", MaskRequestPath(http.Request.Path))`.

- [ ] **Step 4: Run, verify pass.**

- [ ] **Step 5: Commit** — `git commit -m "fix(security): never log reservation manage tokens"`

---

### Task 10: Multipart size limit

**Files:** Modify `src/MyWishes.Api/Program.cs`.

- [ ] **Step 1: Implement** — `builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 6 * 1024 * 1024);` and Kestrel `builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 6 * 1024 * 1024);` (с небольшим запасом над 5 МБ из `UploadEndpoints`).

- [ ] **Step 2: Verify** — existing `UploadEndpointsTests` PASS; manual/integration check that a >5 МБ upload is rejected without buffering.

- [ ] **Step 3: Commit** — `git commit -m "feat(uploads): bound multipart body before buffering"`

---

### Task 11: Test factory disposes host before container

**Files:** Modify `tests/MyWishes.Api.Tests/Infrastructure/MyWishesApiFactory.cs:24`.

- [ ] **Step 1: Implement** — `public override async ValueTask DisposeAsync() { await base.DisposeAsync(); await _postgres.DisposeAsync(); }` (and drop the explicit `IAsyncLifetime.DisposeAsync`).

- [ ] **Step 2: Verify** — `dotnet test MyWishes.slnx` PASS, no leaked-host warnings.

- [ ] **Step 3: Commit** — `git commit -m "test: dispose web host before postgres container"`

---

### Task 12: Remaining coverage gaps (characterization tests)

**Files:**
- Test: `tests/MyWishes.Api.Tests/WishlistEndpointsTests.cs`, `UploadEndpointsTests.cs` (extend)

- [ ] **Step 1: Add tests**

```csharp
[Fact] public async Task Regenerate_slug_changes_and_stays_unique() { /* POST regenerate-slug → 200, slug != old */ }
[Fact] public async Task List_items_returns_owned_items() { /* GET /wishlists/{id}/items → 200 */ }
[Fact] public async Task Uploaded_file_is_served() { /* upload → GET url → 200 + X-Content-Type-Options: nosniff */ }
```

- [ ] **Step 2: Run** — expect PASS (characterization).

- [ ] **Step 3: Commit** — `git commit -m "test: cover regenerate-slug, list-items and upload serving"`

---

## Self-Review

- Spec coverage: B1→T1, B4→T1, B11→T2, B8→T3, B3→T4, B7→T5, B10→T6, B5→T7, B6→T8, B9→T9, B12→T10, T3→T11; gaps (auth flows, IDOR, regenerate, upload serve)→T6/T4/T12.
- Types: `ToResponse(item, bool)` introduced in T3 and consumed in T4 — consistent.
- Review Focus: `ImageUrl` relative → T1; empty `ItemIds` → T2; `javascript:` → T1; `ManageToken` uniqueness → T5; hide leakage → T3/T4.
