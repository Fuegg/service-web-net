using System;

namespace GameServerApi.Models;

public record UserPublic
{
    public int Id { get; init; }
    public string Username { get; init; }
    public Role Role { get; init; }

    public UserPublic(int id, string username, Role role)
    {
        Id = id;
        Username = username;
        Role = role;
    }

    // Méthode de conversion User -> UserPublic
    public static UserPublic FromUser(User user)
    {
        return new UserPublic(user.Id, user.Username, user.Role);
    }
}
