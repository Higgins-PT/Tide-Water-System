#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
namespace TideWaterSystem
{

    [ExecuteInEditMode]
    public class TideSingleton<T> : MonoBehaviour where T : MonoBehaviour
    {
        private static T _instance;

        public static T Instance
        {
            get
            {
                if (_instance == null)
                {
                    var allInstances = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (var instance in allInstances)
                    {
                        if (!IsPrefab(instance))
                        {
                            _instance = instance;
                            break;
                        }
                    }

                    if (_instance == null)
                    {
#if UNITY_EDITOR
#else
                    GameObject singletonObject = new GameObject(typeof(T).Name);
                    _instance = singletonObject.AddComponent<T>();
#endif
                    }
                }
                return _instance;
            }
        }

        protected TideSingleton() { }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                if (!IsPrefab(this))
                {
                    DestroyImmediate(gameObject);
                }
            }
            else
            {
                _instance = this as T;
            }
        }
        public virtual void PhotonUpdate()
        {

        }
        /// <summary>
        /// 检查对象是否是 Prefab（在编辑器模式下存在的 Prefab 实例）。
        /// </summary>
        private static bool IsPrefab(Object obj)
        {
#if UNITY_EDITOR
            return UnityEditor.PrefabUtility.IsPartOfPrefabAsset(obj);
#else
        return false;
#endif
        }
        public virtual void ResetSystem()
        {

        }

        public virtual void ReleaseSystem()
        {

        }
        public virtual void DestroySystem()
        {

        }
        public void Update()
        {

        }
        public void OnDestroy()
        {
            ReleaseSystem();
            DestroySystem();

        }
        void OnEnable()
        {
#if UNITY_EDITOR
            SceneVisibilityManager.instance.DisablePicking(gameObject, true);
#endif
        }
        public void OnDisable()
        {
#if UNITY_EDITOR
            SceneVisibilityManager.instance.EnablePicking(gameObject, true);
#endif
            ReleaseSystem();
        }
    }
}