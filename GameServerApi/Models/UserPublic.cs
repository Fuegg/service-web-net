using System;

namespace GameServerApi.Models;

public record class UserPublic{

    public int Id { get; set; }
    public string Username { get; set; }
    public Role Role { get; set; }

    public UserPublic(int id, string username, Role role)
    {
        Id = id;
        Username = username;
        Role = role;
    }
}
