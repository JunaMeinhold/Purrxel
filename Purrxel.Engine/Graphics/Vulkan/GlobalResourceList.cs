namespace Purrxel.Engine.Graphics.Vulkan
{
    /// <summary>Bindings shared by every pipeline. A pipeline's own bindings take precedence.</summary>
    public static class GlobalResourceList
    {
        private static readonly Dictionary<string, object> values = [];
        private static readonly List<ResourceBindingList> lists = [];
        private static readonly Lock gate = new();

        public static void SetSRV(string name, IShaderResourceView? srv) => Set(name, srv);

        public static void SetUAV(string name, IUnorderedAccessView? uav) => Set(name, uav);

        public static void SetCBV(string name, IBuffer? cbv) => Set(name, cbv);

        public static void SetSampler(string name, ISamplerState? sampler) => Set(name, sampler);

        private static void Set(string name, object? value)
        {
            lock (gate)
            {
                values.TryGetValue(name, out var oldValue);
                if (value is null)
                {
                    values.Remove(name);
                }
                else
                {
                    values[name] = value;
                }

                for (int i = 0; i < lists.Count; i++)
                {
                    lists[i].GlobalChanged(name, oldValue, value);
                }
            }
        }

        /// <summary>Starts forwarding changes to the list and gives it the current values.</summary>
        internal static void Attach(ResourceBindingList list)
        {
            lock (gate)
            {
                if (!lists.Contains(list))
                {
                    lists.Add(list);
                }

                foreach (var pair in values)
                {
                    list.GlobalChanged(pair.Key, null, pair.Value);
                }
            }
        }

        internal static void Detach(ResourceBindingList list)
        {
            lock (gate)
            {
                lists.Remove(list);
            }
        }
    }
}
