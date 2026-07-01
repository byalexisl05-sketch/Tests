using System;
using Api.Features.Users.CreateUser;
using Api.Features.Users.GetUsers;
using Bogus;

namespace Api.Tests.TestInfrastructure;

public static class UserFactory
{
    private static readonly Faker Faker = new Faker("es");

    public static CreateUserCommand CreateCreateUserCommand()
    {
        return new CreateUserCommand(
            Faker.Name.FirstName(),
            Faker.Name.LastName(),
            Faker.Internet.Email()
        );
    }

    public static UserDto CreateUserDto(string? firstName = null, string? lastName = null, string? email = null)
    {
        return new UserDto(
            Guid.NewGuid(),
            firstName ?? Faker.Name.FirstName(),
            lastName ?? Faker.Name.LastName(),
            email ?? Faker.Internet.Email(),
            DateTime.UtcNow
        );
    }
}
