namespace Purrxel.Engine.Scripting
{
    using Purrxel.Engine.Queries.Generic;
    using Purrxel.Engine.Scenes;

    public class ScriptSystem : ISceneSystem
    {
        private readonly ComponentTypeQuery<ScriptComponent> components = new();

        public SystemFlags Flags { get; } = SystemFlags.Update | SystemFlags.FixedUpdate | SystemFlags.Awake | SystemFlags.Destroy;
        public string Name { get; } = "Script System";

        public void Awake(Scene scene)
        {
            components.OnAdded += OnAdded;
            components.OnRemoved += OnRemoved;
            scene.QueryManager.AddQuery(components);
        }

        private void OnRemoved(GameObject gameObject, ScriptComponent component)
        {
            component.Destroy();
        }

        private void OnAdded(GameObject gameObject, ScriptComponent component)
        {
            component.Awake();
        }

        public void Update(float delta)
        {
            for (int i = 0; i < components.Count; i++)
            {
                components[i].Update();
            }
        }

        public void FixedUpdate()
        {
            for (int i = 0; i < components.Count; i++)
            {
                components[i].FixedUpdate();
            }
        }

        public void Destroy()
        {
            foreach (var component in components)
            {
                component.Destroy();
            }
        }
    }
}