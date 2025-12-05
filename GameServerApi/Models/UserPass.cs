using System;

namespace GameServerApi.Models;

public record UserPass
{
    public string Username { get; init; }
    public string Password { get; init; }

    public UserPass(string username, string password)
    {
        Username = username;
        Password = password;
    }
}
