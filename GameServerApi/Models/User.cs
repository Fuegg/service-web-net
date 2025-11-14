using System;

namespace GameServerApi.Models;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = null!;
    public string Password { get; set; } = null!;
    public Role Role { get; set; }

    public User(){ }

    public User(string Username, string Password, Role Role)
    {
        this.Username = Username;
        this.Password = Password;
        this.Role = Role;
    }
}
