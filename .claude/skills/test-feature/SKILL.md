---
name: test-feature
description: Use when writing automated tests for a Wavelengths feature. Defines the test stack, project layout, naming, and boilerplate per test type (unit tests for now), and — most importantly — how to turn a use case from USECASE.md into a complete set of test cases covering expected behavior, exceptions, errors, and alternative flows.
---

# Test a Feature

How tests are written in Wavelengths. The goal is that the tests are the
**proof a feature meets its use case** — every main-flow step and every listed
exception is covered. Read this fully before writing tests.

## Test stack (chosen for low-friction integration)

- **xUnit** — framework. Runs under `dotnet test`, no extra tooling.
- **SQLite in-memory** — for anything touching `AppDbContext`. A real SQLite DB
  in memory, so **unique constraints, composite keys, and FK delete rules are
  enforced** (an EXCEPTION-path test like "duplicate membership is rejected" is
  only trustworthy with real constraints). Use
  `Wavelengths.Tests.Infrastructure.SqliteInMemoryDatabase`.
- **NSubstitute** — mock external dependencies only (Spotify client, SignalR
  hub context, time, etc.). Do **not** mock `AppDbContext` — use the real
  in-memory DB instead.
- **xUnit built-in `Assert`** — no extra assertion library.

## Where tests live & naming

- Mirror the feature-first source layout:
  `tests/Wavelengths.Tests/Features/<Feature>/<Subject>Tests.cs`.
- Namespace: `Wavelengths.Tests.Features.<Feature>`.
- One test class per subject under test (`ForumsControllerTests`,
  `InviteServiceTests`).
- Test method name: **`Method_Scenario_Expectation`**, e.g.
  `Create_WhenNameEmpty_ReturnsValidationError`,
  `Join_WhenForumFull_DeniesAndReturnsError`.
- Structure every test as **Arrange / Act / Assert** with those comment markers.

## Deriving test cases from a use case (the important part)

Open `USECASE.md` and find the use case(s) the feature implements. For **each**
use case, produce test cases in these four categories. Also check `ERD.md` for
constraints/delete rules that imply additional cases.

| Category | Where it comes from | What to assert |
|---|---|---|
| **Expected behavior** | Each step of the **Main Flow** | The happy path succeeds and produces the right result/state (e.g. row created, redirect returned, message persisted). |
| **Exceptions** | Each bullet under **Exceptions** | The specific failure is handled the way the use case says — denied, error shown, not sent, etc. One test per exception bullet. |
| **Errors** | Failures of external/infra dependencies | Spotify unreachable, DB constraint violation, SignalR drop → the feature degrades gracefully (error surfaced, nothing half-written). |
| **Alternative behavior** | "so the app just…" branches & ERD rules | Idempotent/edge branches (already a member → just open it; nothing playing → no current song; cascade vs restrict on delete). |

Rules:
- **Every Main Flow** gets at least one happy-path test.
- **Every Exception bullet** gets its own test — these are requirements, not
  optional edge cases.
- Prefer **`[Theory]` + `[InlineData]`** for the same rule over many inputs
  (e.g. `MaxCapacity` of `0` and `-1` both rejected).

### Worked example — UC-03 "Create a Chat Forum"

Main flow → `Create_WithValidInput_PersistsForumAndAddsOwnerAsMember`
Exception (empty name) → `Create_WhenNameEmpty_ReturnsValidationError`
Exception (empty max) → `Create_WhenMaxCapacityMissing_ReturnsValidationError`
ERD (`MaxCapacity > 0`) → `Create_WhenMaxCapacityNotPositive_ReturnsValidationError` (Theory: 0, -1)
ERD (owner row, unique membership) → `Create_AddsOwnerMembershipExactlyOnce`

## Boilerplate

### Unit test — controller/service touching the database

```csharp
using Microsoft.AspNetCore.Mvc;
using Wavelengths.Core.Data;
using Wavelengths.Tests.Infrastructure;

namespace Wavelengths.Tests.Features.Forums;

public class ForumsControllerTests
{
    [Fact]
    public async Task Create_WithValidInput_PersistsForumAndAddsOwnerAsMember()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var context = database.CreateContext();
        var controller = new ForumsController(context); // + fakes as needed

        // Act
        var result = await controller.Create(new CreateForumViewModel
        {
            Name = "Jazz Heads", MaxCapacity = 10,
        });

        // Assert — verify state through a FRESH context, not the one we wrote with
        using var verify = database.CreateContext();
        var forum = Assert.Single(verify.Forums);
        Assert.Equal("Jazz Heads", forum.Name);
        Assert.Single(verify.ForumMembers, m => m.ForumId == forum.Id);
    }

    [Fact]
    public async Task Create_WhenNameEmpty_ReturnsValidationError()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var context = database.CreateContext();
        var controller = new ForumsController(context);
        controller.ModelState.AddModelError("Name", "required");

        // Act
        var result = await controller.Create(new CreateForumViewModel { Name = "" });

        // Assert
        Assert.IsType<ViewResult>(result);          // redisplay form, not a redirect
        using var verify = database.CreateContext();
        Assert.Empty(verify.Forums);                // nothing persisted
    }
}
```

### Unit test — mocking an external dependency (NSubstitute)

```csharp
using NSubstitute;

// Spotify reachable → results shown
var spotify = Substitute.For<ISpotifyClient>();
spotify.SearchAsync("daft punk", Arg.Any<CancellationToken>())
       .Returns(new[] { new TrackResult("id", "One More Time", "Daft Punk") });

// Spotify unreachable (UC-09 exception) → error path
spotify.SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
       .Returns<Task<IReadOnlyList<TrackResult>>>(_ => throw new HttpRequestException());
```

### Asserting an exception is thrown

```csharp
await Assert.ThrowsAsync<CapacityExceededException>(
    () => service.JoinAsync(forumId, userId));
```

## After generating the tests — required output

Produce a **summary list of the test cases created**, grouped by use case and
category, so the result is reviewable at a glance. Format:

```
UC-03 Create a Chat Forum
  Expected:    Create_WithValidInput_PersistsForumAndAddsOwnerAsMember
  Exception:   Create_WhenNameEmpty_ReturnsValidationError
  Exception:   Create_WhenMaxCapacityMissing_ReturnsValidationError
  Alternative: Create_AddsOwnerMembershipExactlyOnce
```

## Definition of done

- Every main flow has a passing happy-path test.
- Every exception bullet from the use case has its own test.
- External-dependency failures and relevant ERD constraints are covered.
- `dotnet test` passes for the new tests.
- The summary list of test cases has been produced.
