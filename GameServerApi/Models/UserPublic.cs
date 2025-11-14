using System;

namespace GameServerApi.Models;

public class UserPublic{

    public int Id { get; set; }
    public string Pseudo { get; set; }
    public Role Role { get; set; }

    public UserPublic(int id, string pseudo, Role role){

        Id = id;
        Pseudo = pseudo;
        Role = role;
    }
}
