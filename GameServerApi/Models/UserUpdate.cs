using System;

namespace GameServerApi.Models;

public class UserUpdate : UserInfo
{
    public Role? Role { get; set; }
}
