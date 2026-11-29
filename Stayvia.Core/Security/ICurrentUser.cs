using db1.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Stayvia.Core.Security
{
    public interface ICurrentUser
    {
        User? User { get; }
        bool IsLoggedIn => User is not null;
        string? Role => User?.Role;
    }
}
