using System;

namespace GameServerApi.Models;

public class User{
    public int Id { get; set; }
    public string Pseudo { get; set; } = string.Empty;
    public string Mdp { get; set; } = string.Empty;
    public Role Role { get; set; }

    public User(){ }

    public User(string pseudo, string mdp, Role role){
        Pseudo = pseudo;
        Mdp = mdp;
        Role = role;
    }
}
