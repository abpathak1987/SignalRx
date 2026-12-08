using Microsoft.AspNetCore.Mvc;
using SignalRx.Domain.Lists;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Api.Controllers;

/// <summary>The powered lists in the admin's own workspace.</summary>
[Route("api/powered-lists")]
public class PoweredListsController(CurrentUser currentUser, SignalRxDbContext db) : ListsController(currentUser, db)
{
    protected override ListKind Kind => ListKind.Powered;
}
