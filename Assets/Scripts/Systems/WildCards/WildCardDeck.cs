using System.Collections.Generic;
using UnityEngine;

namespace Evergreen.Systems
{
    /// <summary>
    /// The list of cards the WildCardManager shuffles and draws from. A card listed twice appears twice.
    /// Create via Assets > Create > Evergreen > Wild Card Deck.
    /// </summary>
    [CreateAssetMenu(menuName = "Evergreen/Wild Card Deck", fileName = "WildCardDeck")]
    public class WildCardDeck : ScriptableObject
    {
        public List<WildCard> cards = new List<WildCard>();
    }
}
