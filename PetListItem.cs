using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GifPets
{
    /// <summary>
    /// contains a name and a reference to the window instance
    /// </summary>
    public class PetListItem
    {
        public string Name { get; }
        public PetWindow Pet { get; }

        public PetListItem(string name, PetWindow pet)
        {
            Name = name;
            Pet = pet;
        }
    }
}
