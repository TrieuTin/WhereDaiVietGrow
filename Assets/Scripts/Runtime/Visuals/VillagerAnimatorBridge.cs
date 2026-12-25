using System.Collections.Generic;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Runtime.Visuals
{
    /// <summary>
    /// Bridges Pure C# Villager/Buffalo simulation state onto optional Unity Animator controllers
    /// attached to custom Blender .fbx character prefabs, while discovering standard Empty Sockets
    /// (Socket_Carry, Socket_Weapon, Socket_Cargo / CarriedCargo).
    /// Safely caches valid parameter hashes so missing parameters never emit Unity Console warnings.
    /// </summary>
    public class VillagerAnimatorBridge : MonoBehaviour
    {
        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashIsMoving = Animator.StringToHash("IsMoving");
        private static readonly int HashIsWorking = Animator.StringToHash("IsWorking");
        private static readonly int HashIsCarrying = Animator.StringToHash("IsCarrying");
        private static readonly int HashIsSleeping = Animator.StringToHash("IsSleeping");
        private static readonly int HashIsDefending = Animator.StringToHash("IsDefending");
        private static readonly int HashIsSocializing = Animator.StringToHash("IsSocializing");

        private Animator _animator;
        private RuntimeAnimatorController _cachedController;
        private bool _paramsCached;
        private bool _socketsInitialized;
        private readonly HashSet<int> _floatParams = new HashSet<int>();
        private readonly HashSet<int> _boolParams = new HashSet<int>();

        public Transform CarrySocket { get; private set; }
        public Transform WeaponSocket { get; private set; }
        public Transform CargoSocket { get; private set; }
        public bool HasValidAnimator => _animator != null && _animator.runtimeAnimatorController != null;

        private void Awake()
        {
            if (!_socketsInitialized)
                InitializeSockets();
        }

        /// <summary>
        /// Discovers child Animator, caches valid Animator parameter hashes, and resolves
        /// standard Blender Empty Sockets recursively.
        /// </summary>
        public void InitializeSockets()
        {
            _socketsInitialized = true;
            _animator = GetComponentInChildren<Animator>(true);
            CarrySocket = FindChildRecursive(transform, "Socket_Carry");
            WeaponSocket = FindChildRecursive(transform, "Socket_Weapon");
            CargoSocket = FindChildRecursive(transform, "Socket_Cargo")
                ?? FindChildRecursive(transform, "CarriedCargo");

            _paramsCached = false;
            _cachedController = null;
            _floatParams.Clear();
            _boolParams.Clear();

            TryCacheAnimatorParameters();
        }

        /// <summary>
        /// Safely pushes Villager state parameters to the Animator when a valid controller is bound.
        /// </summary>
        public void SyncVillagerState(
            VillagerState state,
            bool isMoving,
            bool isCarrying,
            bool isMilitia,
            float moveSpeed01)
        {
            if (!_socketsInitialized)
                InitializeSockets();

            if (!EnsureParametersReady())
                return;

            float clampedSpeed = isMoving ? Mathf.Clamp01(moveSpeed01) : 0f;
            bool isWorking = state == VillagerState.Working || state == VillagerState.Building;
            bool isSleeping = state == VillagerState.Sleeping;
            bool isDefending = isMilitia || state == VillagerState.Defending;
            bool isSocializing = state == VillagerState.Socializing;

            SetFloatIfPresent(HashSpeed, clampedSpeed);
            SetBoolIfPresent(HashIsMoving, isMoving);
            SetBoolIfPresent(HashIsWorking, isWorking);
            SetBoolIfPresent(HashIsCarrying, isCarrying);
            SetBoolIfPresent(HashIsSleeping, isSleeping);
            SetBoolIfPresent(HashIsDefending, isDefending);
            SetBoolIfPresent(HashIsSocializing, isSocializing);
        }

        /// <summary>
        /// Safely pushes Water Buffalo state parameters to the Animator when a valid controller is bound.
        /// </summary>
        public void SyncBuffaloState(bool isMoving, bool isCarrying, bool isPlowing)
        {
            if (!_socketsInitialized)
                InitializeSockets();

            if (!EnsureParametersReady())
                return;

            float speed = isMoving ? (isPlowing ? 0.65f : 1.0f) : 0f;
            SetFloatIfPresent(HashSpeed, speed);
            SetBoolIfPresent(HashIsMoving, isMoving);
            SetBoolIfPresent(HashIsCarrying, isCarrying);
            SetBoolIfPresent(HashIsWorking, isPlowing);
        }

        private bool EnsureParametersReady()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null)
                return false;

            if (!_animator.isActiveAndEnabled)
                return false;

            if (!_paramsCached || _cachedController != _animator.runtimeAnimatorController)
                TryCacheAnimatorParameters();

            return _paramsCached && _animator.isInitialized;
        }

        private void TryCacheAnimatorParameters()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null)
                return;

            if (!_animator.isActiveAndEnabled)
                return;

            if (!_animator.isInitialized)
                _animator.Rebind();

            if (!_animator.isInitialized)
                return;

            _floatParams.Clear();
            _boolParams.Clear();

            AnimatorControllerParameter[] parameters = _animator.parameters;
            if (parameters != null)
            {
                for (int i = 0; i < parameters.Length; i++)
                {
                    var p = parameters[i];
                    if (p.type == AnimatorControllerParameterType.Float)
                        _floatParams.Add(p.nameHash);
                    else if (p.type == AnimatorControllerParameterType.Bool)
                        _boolParams.Add(p.nameHash);
                }
            }

            _cachedController = _animator.runtimeAnimatorController;
            _paramsCached = true;
        }

        private void SetFloatIfPresent(int hash, float value)
        {
            if (_floatParams.Contains(hash))
                _animator.SetFloat(hash, value);
        }

        private void SetBoolIfPresent(int hash, bool value)
        {
            if (_boolParams.Contains(hash))
                _animator.SetBool(hash, value);
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == targetName) return child;
                Transform nested = FindChildRecursive(child, targetName);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
