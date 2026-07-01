using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Api.Features.Users.CreateUser;
using Api.Features.Users.GetUsers;
using Api.Features.Users.UpdateUser;
using Api.Features.Users.DeleteUser;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using Api.Tests.TestInfrastructure;

namespace Api.Tests;

[TestFixture]
public class UsersTests
{
    private TestConfiguration<Program> _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        _factory = new TestConfiguration<Program>();
        _client = _factory.CreateClient();
        await _factory.ResetDatabaseAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task CreateUser_ShouldReturnCreatedAndAllowPagedQuery()
    {
        var createCommand = UserFactory.CreateCreateUserCommand();

        var createResponse = await _client.PostAsJsonAsync("/api/users", createCommand);

        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var getResponse = await _client.GetAsync("/api/users?pageNumber=1&pageSize=10");
        getResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var pagedResult = await getResponse.Content.ReadFromJsonAsync<PaginatedResult<UserDto>>();
        pagedResult.ShouldNotBeNull();
        pagedResult!.PageNumber.ShouldBe(1);
        pagedResult.PageSize.ShouldBe(10);
        pagedResult.Items.ShouldContain(u => u.FirstName == createCommand.FirstName && u.LastName == createCommand.LastName && u.Email == createCommand.Email);
    }

    [Test]
    public async Task GetUserById_ShouldReturnUserWhenExists()
    {
        var createCommand = UserFactory.CreateCreateUserCommand();

        var createResponse = await _client.PostAsJsonAsync("/api/users", createCommand);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var createdBody = await createResponse.Content.ReadFromJsonAsync<Dictionary<string, Guid>>();
        createdBody.ShouldNotBeNull();
        createdBody!.ShouldContainKey("id");

        var userId = createdBody["id"];
        var getResponse = await _client.GetAsync($"/api/users/{userId}");

        getResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var user = await getResponse.Content.ReadFromJsonAsync<UserDto>();
        user.ShouldNotBeNull();
        user!.Id.ShouldBe(userId);
        user.FirstName.ShouldBe(createCommand.FirstName);
        user.LastName.ShouldBe(createCommand.LastName);
        user.Email.ShouldBe(createCommand.Email);
    }

    [Test]
    public async Task GetUserById_ShouldReturnNotFoundWhenMissing()
    {
        var missingId = Guid.NewGuid();

        var getResponse = await _client.GetAsync($"/api/users/{missingId}");

        getResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task GetUsersQuery_ThroughMediatRPipeline_ShouldReturnPage()
    {
        var scope = _factory.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new GetUsersQuery(PageNumber: 1, PageSize: 10));

        result.ShouldNotBeNull();
        result.PageNumber.ShouldBe(1);
        result.PageSize.ShouldBe(10);
        result.Items.Count.ShouldBeGreaterThanOrEqualTo(0);
    }

    [Test]
    public async Task UpdateUser_ShouldUpdateUserSuccessfully()
    {
        var createCommand = UserFactory.CreateCreateUserCommand();
        var createResponse = await _client.PostAsJsonAsync("/api/users", createCommand);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var createdBody = await createResponse.Content.ReadFromJsonAsync<Dictionary<string, Guid>>();
        var userId = createdBody!["id"];

        var updateCommand = new UpdateUserCommand(
            Id: userId,
            FirstName: "Juan",
            LastName: "Pérez",
            Email: "juan.perez@example.com"
        );

        var updateResponse = await _client.PutAsJsonAsync($"/api/users/{userId}", updateCommand);
        updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var getResponse = await _client.GetAsync($"/api/users/{userId}");
        var updatedUser = await getResponse.Content.ReadFromJsonAsync<UserDto>();
        updatedUser!.FirstName.ShouldBe("Juan");
        updatedUser.LastName.ShouldBe("Pérez");
        updatedUser.Email.ShouldBe("juan.perez@example.com");
    }

    [Test]
    public async Task UpdateUser_ShouldReturnNotFoundWhenUserDoesNotExist()
    {
        var nonExistentId = Guid.NewGuid();
        var updateCommand = new UpdateUserCommand(
            Id: nonExistentId,
            FirstName: "Juan",
            LastName: "Pérez",
            Email: "juan.perez@example.com"
        );

        var updateResponse = await _client.PutAsJsonAsync($"/api/users/{nonExistentId}", updateCommand);
        updateResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task DeleteUser_ShouldSoftDeleteUserSuccessfully()
    {
        var createCommand = UserFactory.CreateCreateUserCommand();
        var createResponse = await _client.PostAsJsonAsync("/api/users", createCommand);
        var createdBody = await createResponse.Content.ReadFromJsonAsync<Dictionary<string, Guid>>();
        var userId = createdBody!["id"];

        var deleteResponse = await _client.DeleteAsync($"/api/users/{userId}");
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var getResponse = await _client.GetAsync($"/api/users/{userId}");
        getResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task DeleteUser_ShouldReturnNotFoundWhenUserDoesNotExist()
    {
        var nonExistentId = Guid.NewGuid();

        var deleteResponse = await _client.DeleteAsync($"/api/users/{nonExistentId}");
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task DeleteUser_ShouldPreventDoubleDeletion()
    {
        var createCommand = UserFactory.CreateCreateUserCommand();
        var createResponse = await _client.PostAsJsonAsync("/api/users", createCommand);
        var createdBody = await createResponse.Content.ReadFromJsonAsync<Dictionary<string, Guid>>();
        var userId = createdBody!["id"];

        var firstDeleteResponse = await _client.DeleteAsync($"/api/users/{userId}");
        firstDeleteResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var secondDeleteResponse = await _client.DeleteAsync($"/api/users/{userId}");
        secondDeleteResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
