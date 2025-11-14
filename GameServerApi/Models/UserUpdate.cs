using System;

namespace GameServerApi.Models;

public record UserUpdate
{
    public string? Username { get; init; }
    public string? Password { get; init; }
    public Role? Role { get; init; }

    public UserUpdate(string? username = null, string? password = null, Role? role = null)
    {
        Username = username;
        Password = password;
        Role = role;
    }
}
