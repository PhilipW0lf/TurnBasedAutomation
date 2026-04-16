namespace Automation.Classes
{
    using System.Collections.Generic;
    using UnityEngine;

    [System.Serializable]
    public class SimpleStorage
    {
        public Dictionary<Item, int> items = new Dictionary<Item, int>();

        public int GetAmount(Item item)
        {
            if (item == null) return 0;
            return items.ContainsKey(item) ? items[item] : 0;
        }

        public bool Has(Item item, int amount)
        {
            if (item == null) return false;
            return items.ContainsKey(item) && items[item] >= amount;
        }

        public void Add(Item item, int amount)
        {
            if (item == null || amount <= 0) return;

            if (!items.ContainsKey(item))
                items[item] = 0;

            items[item] += amount;
        }

        public int AddWithLimit(Item item, int amount, int limit)
        {
            if (item == null || amount <= 0) return 0;
            
            int current = GetAmount(item);
            int canAdd = Mathf.Max(0, limit - current);
            int actualToAdd = Mathf.Min(amount, canAdd);

            if (actualToAdd > 0)
            {
                Add(item, actualToAdd);
            }

            return actualToAdd;
        }

        public bool Remove(Item item, int amount)
        {
            if (item == null || amount <= 0) return false;
            if (!Has(item, amount))
                return false;

            items[item] -= amount;
            
            // Optional: clean up empty slots
            if (items[item] <= 0)
                items.Remove(item);
                
            return true;
        }
    }
}