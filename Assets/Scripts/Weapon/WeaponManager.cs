using System.Collections.Generic;
using UnityEngine;

public class WeaponManager : MonoBehaviour
{
    [SerializeField]
    private Player owner;

    [SerializeField]
    private Transform weaponParent; // 무기들 담을 부모 (비우면 ownerTransform 사용)

    [SerializeField]
    private CodeEditor codeEditor; // 씬의 단일 CodeEditor


#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [SerializeField] private WeaponDefinition[] debugDrones;
    private bool summonedDebugDrones;

    internal void SummonDebugDrones()
    {
        if (summonedDebugDrones || debugDrones == null || debugDrones.Length == 0)
            return;

        summonedDebugDrones = true;
        foreach (WeaponDefinition drone in debugDrones)
        {
            if (drone != null && !activeWeapons.Exists(weapon => weapon != null && weapon.Definition == drone))
                AddWeapon(drone);
        }
    }
#endif

    private readonly List<WeaponBase> activeWeapons = new();
    public IReadOnlyList<WeaponBase> ActiveWeapons => activeWeapons;

    internal void ActivateAssist(Enemy target)
    {
        foreach (WeaponBase drone in activeWeapons)
            if (drone && target && target.CurrentHealth > 0f) drone.PulseAssist(target);
    }

    public WeaponBase AddWeapon(WeaponDefinition definition)
    {
        if (owner == null && weaponParent != null)
            owner = weaponParent.GetComponentInParent<Player>();

        if (owner == null)
            owner = GetComponentInParent<Player>();

        if (owner == null)
        {
            Debug.LogError("[WeaponManager] No player is assigned as the weapon owner.", this);
            return null;
        }

        Transform ownerTransform = owner.transform;
        if (definition == null || definition.prefab == null)
        {
            Debug.LogWarning("[WeaponManager] 무기 정의 또는 프리팹이 없습니다.");
            return null;
        }

        Transform parent = weaponParent != null ? weaponParent : ownerTransform;
        GameObject instance = Instantiate(definition.prefab, parent);

        WeaponBase weaponBase = instance.GetComponent<WeaponBase>();
        CodeController codeController = instance.GetComponent<CodeController>();

        if (weaponBase == null)
        {
            Debug.LogWarning("[WeaponManager] 프리팹에 WeaponBase가 없습니다.");
            Destroy(instance);
            return null;
        }

        if (codeController != null && codeEditor != null)
            codeController.SetEditor(codeEditor);

        // 여러 무기가 한 지점에서 겹치지 않도록 시작 각도 분산
        float startAngle = activeWeapons.Count * (360f / (activeWeapons.Count + 1));
        weaponBase.Initialize(definition, ownerTransform, startAngle);
        if (codeEditor != null && codeEditor.IsReady)
            weaponBase.HandleCodeRefreshed(codeEditor.Chains);

        activeWeapons.Add(weaponBase);
        if (weaponBase.IsFollowUp)
            weaponBase.SetEscortIndex(activeWeapons.FindAll(w => w && w.IsFollowUp).Count - 1);
        else
            RedistributeOrbit(definition);
        return weaponBase;
    }

    private void RedistributeOrbit(WeaponDefinition definition)
    {
        int count = 0;
        foreach (WeaponBase weapon in activeWeapons)
        {
            if (weapon != null && weapon.Definition == definition)
                count++;
        }
        if (count < 2)
            return;

        float spacing = 360f / count;
        WeaponBase leader = null;
        int index = 0;
        foreach (WeaponBase weapon in activeWeapons)
        {
            if (weapon == null || weapon.Definition != definition)
                continue;

            if (index == 0)
                leader = weapon;
            else
                weapon.FollowOrbit(leader, spacing * index);
            index++;
        }
    }
}
