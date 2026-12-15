using System.Net;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.AddSongListItem;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.ChangeSongListOrder;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.CreateSongList;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.DeleteSongList;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.RemoveSongListItem;
using ElectronicLibrary.Application.CQRS.SongLists.Commands.UpdateSongList;
using ElectronicLibrary.Application.CQRS.SongLists.Queries.GetSongListById;
using ElectronicLibrary.Application.CQRS.SongLists.Queries.GetSongLists;
using ElectronicLibrary.Application.Models;
using ElectronicLibrary.Domain.Models;
using ElectronicLibrary.Persistence.Identity;
using ElectronicLibrary.Persistence.Seeder;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElectronicLibrary.Api.Controllers;

// Everyone who can browse the library sees the public lists. Creating and changing lists needs an account, since a
// guest has none to own them. Who may touch which list is decided in the handlers (SongListRules).
[Authorize(Policy = AuthPolicies.CanRead)]
public class SongListsController(IMediator mediator) : BaseController(mediator)
{
    private const string AccountRoles = RoleSeeder.ReaderRole + "," + RoleSeeder.AdminRole;

    [HttpGet]
    [ProducesResponseType(typeof(Response<List<SongListModel>>), (int)HttpStatusCode.OK)]
    public async Task<ActionResult> GetAll([FromQuery] GetSongListsQuery query) =>
        await ExecuteQuery(async () => await _mediator.Send(query));

    [HttpGet("{Id}")]
    [ProducesResponseType(typeof(Response<SongListDetailsModel>), (int)HttpStatusCode.OK)]
    public async Task<ActionResult> GetById([FromRoute] GetSongListByIdQuery query) =>
        await ExecuteQuery(async () => await _mediator.Send(query));

    [HttpPost]
    [Authorize(Roles = AccountRoles)]
    [ProducesResponseType(typeof(Response<Guid>), (int)HttpStatusCode.Accepted)]
    public async Task<ActionResult> Create([FromBody] CreateSongListRequest request) =>
        await ExecuteCommandWithResult(async () => await _mediator.Send(CreateSongListCommand.Create(request)));

    [HttpPut("{id}")]
    [Authorize(Roles = AccountRoles)]
    [ProducesResponseType((int)HttpStatusCode.Accepted)]
    public async Task<ActionResult> Update([FromRoute] Guid id, [FromBody] UpdateSongListRequest request) =>
        await ExecuteCommand(async () => await _mediator.Send(UpdateSongListCommand.Create(id, request)));

    [HttpDelete("{Id}")]
    [Authorize(Roles = AccountRoles)]
    [ProducesResponseType((int)HttpStatusCode.Accepted)]
    public async Task<ActionResult> Delete([FromRoute] DeleteSongListCommand command) =>
        await ExecuteCommand(async () => await _mediator.Send(command));

    [HttpPut("{Id}/items/{AssetId}")]
    [Authorize(Roles = AccountRoles)]
    [ProducesResponseType((int)HttpStatusCode.Accepted)]
    public async Task<ActionResult> AddItem([FromRoute] AddSongListItemCommand command) =>
        await ExecuteCommand(async () => await _mediator.Send(command));

    [HttpDelete("{Id}/items/{AssetId}")]
    [Authorize(Roles = AccountRoles)]
    [ProducesResponseType((int)HttpStatusCode.Accepted)]
    public async Task<ActionResult> RemoveItem([FromRoute] RemoveSongListItemCommand command) =>
        await ExecuteCommand(async () => await _mediator.Send(command));

    [HttpPut("changeOrder")]
    [Authorize(Roles = AccountRoles)]
    [ProducesResponseType((int)HttpStatusCode.Accepted)]
    public async Task<ActionResult> ChangeListOrder([FromBody] ChangeSongListOrderCommand command) =>
        await ExecuteCommand(async () => await _mediator.Send(command));
}
