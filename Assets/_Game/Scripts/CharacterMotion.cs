using System.Collections.Generic;
using UnityEngine;

namespace TowerTrials
{
    public enum CombatPose { Anticipate, Flight, Windup, Strike, Recover, Guard, Recoil, Defeat, Celebrate }

    // A small procedural rig for the starter mesh pieces. Gameplay moves the outer root;
    // this component owns only the inner body, shoulder, head and leg pivots.
    public sealed class CharacterMotion : MonoBehaviour
    {
        private Transform body, weapon, shield, head, leftLeg, rightLeg, cape;
        private Quaternion capeRest;
        private TrailRenderer trail;
        private bool acting, knight;
        private float phase, readiness;
        private bool targeted;
        private Transform[] joints;
        private Quaternion[] transitionPose;
        private Transform hips;
        private Vector3 transitionHip;
        public void SetTargeted(bool value) => targeted = value;
        private float landingTime, landingStrength;
        private CombatPose previousPose = CombatPose.Recover;
        private Renderer[] surfaces;
        private Animator importedAnimator;
        private float importedAnimatorSpeed;
        private bool importedPoseActive;
        private static readonly int ImportedIdle = Animator.StringToHash("Base Layer.Blend");
        private static readonly int ImportedAttack = Animator.StringToHash("Base Layer.Attack");
        private static readonly int ImportedJump = Animator.StringToHash("Base Layer.Jump");
        private static readonly int ImportedDeath = Animator.StringToHash("Base Layer.Death");
        private Color[] surfaceColors;
        private MaterialPropertyBlock hitProperties;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public Transform SwordTip { get; private set; }
        public int SwingCount { get; private set; }
        public bool HasWeaponRig => weapon != null;
        public bool HasImportedVisual => importedAnimator != null;

        public void Configure(bool isKnight)
        {
            if (body != null) return;
            knight = isKnight;
            // Native Unity objects must be allocated on the main thread, not by the scene loader's constructor.
            hitProperties = new MaterialPropertyBlock();
            surfaces = GetComponentsInChildren<Renderer>();
            surfaceColors = new Color[surfaces.Length];
            for (int i = 0; i < surfaces.Length; i++) surfaceColors[i] = surfaces[i].sharedMaterial.GetColor(BaseColor);
            phase = transform.position.x * 0.8f + transform.position.y * 1.7f;
            var parts = new List<Transform>();
            foreach (Transform child in transform) parts.Add(child);
            body = Pivot("BodyRig", transform, Vector3.zero);
            foreach (Transform part in parts) part.SetParent(body, true);
            weapon = Pivot("WeaponShoulder", body, new Vector3(knight ? -0.35f : -0.28f, knight ? 1.15f : 0.95f, 0.05f));
            shield = Pivot("ShieldShoulder", body, new Vector3(0.35f, 1.15f, 0.05f));
            head = Pivot("HeadPivot", body, new Vector3(0, knight ? 1.2f : 0.98f, 0));
            leftLeg = Pivot("LeftHip", body, new Vector3(-0.16f, knight ? 0.65f : 0.55f, 0));
            rightLeg = Pivot("RightHip", body, new Vector3(0.16f, knight ? 0.65f : 0.55f, 0));
            foreach (Transform part in parts)
            {
                string name = part.name;
                if (name == "Cape") { cape = part; capeRest = part.localRotation; continue; }
                if (name.StartsWith("Sword") || name == "Blade" || name.StartsWith("Club") ||
                    ((name.StartsWith("Arm") || name.StartsWith("Pauldron") || name.StartsWith("Goblin arm")) && part.localPosition.x < -0.2f && name != "Armored torso"))
                    part.SetParent(weapon, true);
                else if (name.StartsWith("Shield") || ((name.StartsWith("Arm") || name.StartsWith("Pauldron")) && part.localPosition.x > 0.2f))
                    part.SetParent(shield, true);
                else if (name.StartsWith("Leg") || name.StartsWith("Boot") || name.StartsWith("Goblin leg") || name.StartsWith("Goblin boot"))
                    part.SetParent(part.localPosition.x < 0 ? leftLeg : rightLeg, true);
                else if (name.Contains("Helmet") || name.StartsWith("Eye") || name == "Face" || name == "Visor" ||
                    name.StartsWith("Goblin head") || name.StartsWith("Pointed ear") || name.StartsWith("Glowing eye") || name == "Brow" || name == "Mouth")
                    part.SetParent(head, true);
            }
            SwordTip = Pivot("SwordTip", weapon, new Vector3(-0.13f, 0.67f, 0.10f));
            Idle(0);
        }

        public void UseHeroLoadout(HeroCenterCatalog catalog, HeroProfile profile)
        {
            foreach (Renderer original in surfaces) original.enabled = false;
            GameObject visual = HeroAppearance.Create(catalog, profile, body, 1.65f);
            if (visual == null)
            {
                foreach (Renderer original in surfaces) original.enabled = true;
                return;
            }
            importedAnimator = visual.GetComponentInChildren<Animator>();
            if (importedAnimator != null)
            {
                importedAnimatorSpeed = importedAnimator.speed;
                CacheJoints();
            }
            // Use the mounted weapon's own axis. The legacy shoulder pivot doesn't
            // follow the humanoid animator and used to draw a trail in empty air.
            foreach (Transform item in visual.GetComponentsInChildren<Transform>())
            {
                if (item.name != "Equipped_" + profile.weapon) continue;
                SwordTip.SetParent(item, false);
                SwordTip.localPosition = Vector3.up * HeroAppearance.LocalBoundsOf(item.gameObject).max.y;
                SwordTip.localRotation = Quaternion.identity;
                SwordTip.localScale = Vector3.one;
                break;
            }
            surfaces = visual.GetComponentsInChildren<Renderer>();
            surfaceColors = new Color[surfaces.Length];
            for (int i = 0; i < surfaces.Length; i++) surfaceColors[i] = surfaces[i].sharedMaterial.GetColor(BaseColor);
        }

        private void CacheJoints()
        {
            var bones = new List<Transform>();
            if (importedAnimator.isHuman)
            {
                hips = importedAnimator.GetBoneTransform(HumanBodyBones.Hips);
                for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
                {
                    var joint = importedAnimator.GetBoneTransform((HumanBodyBones)i);
                    if (joint != null) bones.Add(joint);
                }
            }
            joints = bones.ToArray();
            transitionPose = new Quaternion[joints.Length];
        }

        public void BeginSwing(bool surge)
        {
            if (!Application.isPlaying || GamePreferences.ReducedMotion) return;
            if (trail == null)
            {
                trail = SwordTip.gameObject.AddComponent<TrailRenderer>();
                trail.emitting = false;
                trail.sharedMaterial = Resources.Load<Material>("Materials/FX_Slash");
                trail.minVertexDistance = 0.012f;
                trail.numCornerVertices = 4;
                trail.endWidth = 0.006f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
            }
            trail.time = surge ? 0.145f : 0.11f;
            trail.startWidth = surge ? 0.24f : 0.16f;
            trail.startColor = Color.white;
            trail.endColor = surge ? new Color(1, 0.38f, 0.035f, 0) : new Color(0.12f, 0.83f, 1, 0);
            trail.Clear();
            trail.emitting = true;
        }

        private static Transform Pivot(string name, Transform parent, Vector3 position)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = position;
            return pivot;
        }

        private void Update()
        {
            if (body == null || acting) return;
            readiness = Mathf.MoveTowards(readiness, targeted ? 1 : 0, Time.deltaTime * 8);
            Idle(Time.time * (knight ? 2.8f : 2.2f) + phase);
            if (trail != null && GamePreferences.ReducedMotion) trail.Clear();
            if (landingTime <= 0) return;
            landingTime = Mathf.Max(0, landingTime - Time.deltaTime);
            float compression = Mathf.Sin((1 - landingTime / 0.22f) * Mathf.PI) * landingStrength;
            if (!GamePreferences.ReducedMotion)
                SetBody(0, 0, -3 * compression, 1 - 0.095f * compression);
        }

        public void ReactToLanding(float strength)
        {
            landingTime = 0.22f;
            landingStrength = Mathf.Clamp01(strength);
        }

        private void Idle(float time)
        {
            float breathe = Mathf.Sin(time);
            // Breathe from the soles so the guards stay planted on falling floors.
            SetBody(0, 0, breathe * 0.8f, 1 + breathe * 0.012f);
            weapon.localRotation = Quaternion.Euler(0, 0, (knight ? 17 : -7) + breathe * 3);
            shield.localRotation = Quaternion.Euler(0, 0, -8 - breathe * 2);
            head.localRotation = Quaternion.Euler(0, breathe * 2, -breathe * 0.8f);
            leftLeg.localRotation = rightLeg.localRotation = Quaternion.identity;
            if (readiness > 0 && !GamePreferences.ReducedMotion) Brace(readiness);
            if (cape != null) cape.localRotation = capeRest * Quaternion.Euler(Mathf.Sin(time - 0.4f) * 4, 0, 0);
        }

        private void Brace(float weight)
        {
            SetBody(0, 0, 4 * weight, 1 - weight * 0.075f);
            weapon.localRotation = Quaternion.Euler(-18 * weight, 16 * weight, -7 - 46 * weight);
            head.localRotation = Quaternion.Euler(7 * weight, 12 * weight, -5 * weight);
            leftLeg.localRotation = Quaternion.Euler(0, 0, -9 * weight);
            rightLeg.localRotation = Quaternion.Euler(0, 0, 7 * weight);
        }

        public void Pose(CombatPose pose, float t)
        {
            acting = true;
            t = Mathf.Clamp01(t);
            if (pose != previousPose && pose == CombatPose.Strike) SwingCount++;
            PoseImported(pose, t);
            previousPose = pose;
            if (trail != null && (pose != CombatPose.Strike || GamePreferences.ReducedMotion)) trail.emitting = false;
            SetBody(0, 0, 0, 1);
            head.localRotation = leftLeg.localRotation = rightLeg.localRotation = Quaternion.identity;
            float angle = 17, shieldAngle = -8;
            switch (pose)
            {
                case CombatPose.Anticipate:
                    SetBody(0.055f * t, 0, -8 * t, 1 - 0.09f * t);
                    break;
                case CombatPose.Flight:
                    float air = Mathf.Sin(t * Mathf.PI);
                    SetBody(0, 0, Mathf.Lerp(8, -5, t), 1 + air * 0.04f);
                    break;
                case CombatPose.Windup:
                    SetBody(t * 0.07f, 0, -5 - 7 * t, 1 - 0.075f * Mathf.Sin(Mathf.PI * t));
                    break;
                case CombatPose.Strike:
                    SetBody(Mathf.Lerp(0.07f, -0.09f, t), 0, Mathf.Lerp(-12, 6, t), 1 - 0.035f * t);
                    break;
                case CombatPose.Recover:
                    SetBody(-0.09f * (1 - t), 0, 6 - 13 * t, 0.965f - 0.045f * t);
                    break;
                case CombatPose.Guard:
                    Brace(t);
                    return;
                case CombatPose.Recoil:
                    float kick = Mathf.Sin(t * Mathf.PI);
                    SetBody(0.16f * kick, 0.08f * kick, 6 - 25 * kick - 12 * t, 0.965f);
                    break;
                case CombatPose.Defeat:
                    float knock = 1 - (1 - t) * (1 - t);
                    // Move back along the guard's own facing, with a delayed head snap.
                    SetBody(0, 0.21f * Mathf.Sin(Mathf.PI * t), 4 + 35 * knock, 0.925f - 0.16f * t);
                    body.localPosition -= Vector3.forward * ((GamePreferences.ReducedMotion ? 0.12f : 0.68f) * knock);
                    head.localRotation = Quaternion.Euler(-22 * knock, -35 * t, 23 * Mathf.Sin(t * Mathf.PI));
                    leftLeg.localRotation = Quaternion.Euler(0, 0, -9 - 28 * t);
                    rightLeg.localRotation = Quaternion.Euler(0, 0, 7 + 19 * t);
                    angle = Mathf.Lerp(-53, 71, knock);
                    break;
                case CombatPose.Celebrate:
                    float spring = Mathf.Sin(t * Mathf.PI);
                    SetBody(0, spring * 0.23f, -7 * spring, 1 - 0.08f * Mathf.Sin(3 * t * Mathf.PI));
                    break;
            }
            weapon.localRotation = Quaternion.Euler(0, 0, angle);
            shield.localRotation = Quaternion.Euler(0, 0, shieldAngle);
            if (cape != null) cape.localRotation = capeRest * Quaternion.Euler(pose == CombatPose.Flight ? 24 : 0, 0, 0);
        }

        private void PoseImported(CombatPose pose, float t)
        {
            if (importedAnimator == null) return;
            int state;
            float progress;
            // Blend from the last evaluated pose, without waiting for Animator exit times.
            // Cache only humanoid bones, leaving equipment, cloth and sockets untouched.
            if (pose != previousPose)
            {
                for (int i = 0; i < joints.Length; i++) transitionPose[i] = joints[i].localRotation;
                if (hips != null) transitionHip = hips.localPosition;
            }
            switch (pose)
            {
                case CombatPose.Anticipate: state = ImportedJump; progress = Mathf.Lerp(0, 0.12f, t); break;
                case CombatPose.Flight: state = ImportedJump; progress = Mathf.Lerp(0.12f, 0.85f, t); break;
                case CombatPose.Windup: state = ImportedAttack; progress = Mathf.Lerp(0, 0.278f, t); break;
                case CombatPose.Strike: state = ImportedAttack; progress = Mathf.Lerp(0.278f, 0.365f, t); break;
                case CombatPose.Recover: state = ImportedAttack; progress = Mathf.Lerp(0.365f, 0.999f, t * t); break;
                case CombatPose.Defeat: state = ImportedDeath; progress = Mathf.Lerp(0, 0.999f, t); break;
                default: return;
            }
            if (!importedAnimator.HasState(0, state)) return;
            if (!importedPoseActive)
            {
                ClearImportedTriggers();
                importedPoseActive = true;
                importedAnimator.speed = 0;
            }
            // The combat coroutine owns the clock. Sampling its phase immediately prevents
            // jump exit times and long controller blends from deferring the swing until home.
            importedAnimator.Play(state, 0, progress);
            importedAnimator.Update(0);
            float blend = pose == CombatPose.Windup ? 0.78f : pose == CombatPose.Flight ? 0.32f :
                pose == CombatPose.Anticipate ? 0.85f : 0;
            if (t < blend)
            {
                float w = Mathf.SmoothStep(0, 1, t / blend);
                for (int i = 0; i < joints.Length; i++)
                    joints[i].localRotation = Quaternion.Slerp(transitionPose[i], joints[i].localRotation, w);
                if (hips != null) hips.localPosition = Vector3.Lerp(transitionHip, hips.localPosition, w);
            }
        }

        private void ClearImportedTriggers()
        {
            foreach (AnimatorControllerParameter parameter in importedAnimator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Trigger)
                    importedAnimator.ResetTrigger(parameter.nameHash);
        }

        private void SetBody(float x, float y, float lean, float stretch)
        {
            if (acting && GamePreferences.ReducedMotion)
            {
                x *= 0.25f; y *= 0.25f; lean *= 0.25f;
                stretch = Mathf.Lerp(1, stretch, 0.25f);
            }
            body.localPosition = new Vector3(x, y, 0);
            body.localRotation = Quaternion.Euler(0, 0, lean);
            body.localScale = new Vector3(1 / Mathf.Sqrt(stretch), stretch, 1);
        }

        public void Release()
        {
            acting = false;
            targeted = false; readiness = 0;
            previousPose = CombatPose.Recover;
            if (importedAnimator != null && importedPoseActive)
            {
                ClearImportedTriggers();
                importedAnimator.speed = importedAnimatorSpeed;
                importedPoseActive = false;
                importedAnimator.Play(ImportedIdle, 0, 0);
                importedAnimator.Update(0);
            }
            HitFlash(0);
            if (trail != null) trail.emitting = false;
            Idle(Time.time * 2.8f + phase);
        }

        public void HitFlash(float amount)
        {
            for (int i = 0; i < surfaces.Length; i++)
            {
                surfaces[i].GetPropertyBlock(hitProperties);
                hitProperties.SetColor(BaseColor, Color.Lerp(surfaceColors[i], new Color(1.8f, 1.65f, 1.3f), amount));
                surfaces[i].SetPropertyBlock(hitProperties);
            }
        }
    }
}
