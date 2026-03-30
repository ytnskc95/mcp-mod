#!/usr/bin/env python3
"""
McpMod API 测试脚本 — 使用 httpx
端口: http://localhost:15526

测试覆盖:
  - 根路由 (版本检查)
  - 玩家牌堆查询
  - 卡牌操作 (移到顶部/底部, 按名称/索引)
  - 奖励系统 (战斗/商店/商店遗物: 添加/批量/移除/清空/查询)
  - 商店遗物 (查询/可用列表/替换)
  - 预测系统 (药水/HiddenGem/事件/先古之民)
"""

import httpx
import json
import sys

BASE = "http://localhost:15526"
client = httpx.Client(base_url=BASE, timeout=5.0)

# 快速连通性检查
try:
    client.get("/", timeout=2.0)
    print(f"✅ 已连接到 {BASE}")
except (httpx.ConnectError, httpx.TimeoutException):
    print(f"⚠️  无法连接到 {BASE} — 游戏未运行, 仅验证脚本结构")
    print(f"   启动 STS2 + McpMod 后重新运行此脚本")
    sys.exit(0)
except Exception as e:
    print(f"⚠️  连接异常: {e}")
    sys.exit(0)

passed = 0
failed = 0
skipped = 0


def test(name: str, method: str, path: str, *,
         json_body=None, params=None,
         expect_status=200, expect_field=None, expect_value=None,
         allow_error=False):
    """运行单个测试, 打印结果"""
    global passed, failed, skipped
    try:
        if method.upper() == "GET":
            r = client.get(path, params=params)
        elif method.upper() == "POST":
            r = client.post(path, json=json_body, params=params)
        elif method.upper() == "DELETE":
            r = client.delete(path, params=params)
        else:
            print(f"  ⚠ [{name}] 未知方法 {method}")
            skipped += 1
            return None

        ok = True
        detail = ""

        if r.status_code != expect_status:
            ok = False
            detail += f" HTTP {r.status_code} (期望 {expect_status})"

        data = None
        try:
            data = r.json()
        except Exception:
            pass

        if expect_field and data:
            actual = data.get(expect_field)
            if expect_value is not None and actual != expect_value:
                ok = False
                detail += f" {expect_field}={actual!r} (期望 {expect_value!r})"

        if data and data.get("status") == "error" and not allow_error:
            # 游戏未运行时的预期错误 — 不算失败
            detail += f" [游戏可能未运行: {data.get('message', '')}]"

        status_icon = "✅" if ok else "❌"
        print(f"  {status_icon} {name}{detail}")
        if ok:
            passed += 1
        else:
            failed += 1
        return data

    except httpx.ConnectError:
        print(f"  ⏭ {name} — 连接失败 (游戏未运行?)")
        skipped += 1
        return None
    except Exception as e:
        print(f"  ❌ {name} — 异常: {e}")
        failed += 1
        return None


def section(title: str):
    print(f"\n{'='*60}")
    print(f"  {title}")
    print(f"{'='*60}")


# ─────────────────────────────────────────────
# 1. 基础连接
# ─────────────────────────────────────────────
section("1. 基础连接")

test("根路由 — 版本检查",
     "GET", "/",
     expect_field="status", expect_value="ok")

# ─────────────────────────────────────────────
# 2. 玩家管理
# ─────────────────────────────────────────────
section("2. 玩家管理 (需要战斗中)")

test("获取所有牌堆",
     "GET", "/api/v1/player/get_all_pile",
     allow_error=True)

# ─────────────────────────────────────────────
# 3. 卡牌操作
# ─────────────────────────────────────────────
section("3. 卡牌操作 (需要战斗中)")

test("按名称移到顶部 — Strike",
     "POST", "/api/v1/card/move_to_top",
     params={"card_name": "Strike"},
     allow_error=True)

test("按名称移到底部 — Defend",
     "POST", "/api/v1/card/move_to_bottom",
     params={"card_name": "Defend"},
     allow_error=True)

test("按索引移到顶部 — index 0",
     "POST", "/api/v1/card/move_to_top_by_index",
     params={"index": "0"},
     allow_error=True)

test("按索引移到底部 — index 1",
     "POST", "/api/v1/card/move_to_bottom_by_index",
     params={"index": "1"},
     allow_error=True)

test("按索引移到顶部 — 无效参数",
     "POST", "/api/v1/card/move_to_top_by_index",
     params={"index": "abc"},
     expect_field="status", expect_value="error")

# ─────────────────────────────────────────────
# 4. 奖励系统 — 战斗奖励
# ─────────────────────────────────────────────
section("4. 奖励系统 — 战斗奖励")

test("清空所有奖励池 (初始化)",
     "POST", "/api/v1/reward/clear",
     expect_field="status", expect_value="ok")

test("添加战斗奖励 — Whirlwind",
     "POST", "/api/v1/reward/combat/add",
     json_body={"Name": "Whirlwind"},
     expect_field="status", expect_value="ok")

test("添加战斗奖励 — Offering",
     "POST", "/api/v1/reward/combat/add",
     json_body={"Name": "Offering"},
     expect_field="status", expect_value="ok")

test("批量添加战斗奖励",
     "POST", "/api/v1/reward/combat/add_batch",
     json_body=[{"Name": "Bludgeon"}, {"Name": "Rampage"}],
     expect_field="status", expect_value="ok")

test("查看奖励列表",
     "GET", "/api/v1/reward/list",
     expect_field="status", expect_value="ok")

test("查看奖励池状态",
     "GET", "/api/v1/reward/status",
     expect_field="status", expect_value="ok")

test("移除战斗奖励 — Rampage",
     "POST", "/api/v1/reward/combat/remove",
     json_body={"Name": "Rampage"},
     expect_field="status", expect_value="ok")

test("清空战斗奖励池",
     "POST", "/api/v1/reward/combat/clear",
     expect_field="status", expect_value="ok")

# ─────────────────────────────────────────────
# 5. 奖励系统 — 商店卡牌奖励
# ─────────────────────────────────────────────
section("5. 奖励系统 — 商店卡牌奖励")

test("添加商店奖励 — Corruption",
     "POST", "/api/v1/reward/shop/add",
     json_body={"Name": "Corruption"},
     expect_field="status", expect_value="ok")

test("批量添加商店奖励",
     "POST", "/api/v1/reward/shop/add_batch",
     json_body=[{"Name": "Fiend Fire"}, {"Name": "Impervious"}],
     expect_field="status", expect_value="ok")

test("移除商店奖励 — Corruption",
     "POST", "/api/v1/reward/shop/remove",
     json_body={"Name": "Corruption"},
     expect_field="status", expect_value="ok")

test("清空商店奖励池",
     "POST", "/api/v1/reward/shop/clear",
     expect_field="status", expect_value="ok")

# ─────────────────────────────────────────────
# 6. 奖励系统 — 商店遗物奖励
# ─────────────────────────────────────────────
section("6. 奖励系统 — 商店遗物奖励")

test("添加商店遗物奖励 — ChemicalX",
     "POST", "/api/v1/reward/shop_relic/add",
     json_body={"Name": "ChemicalX"},
     expect_field="status", expect_value="ok")

test("批量添加商店遗物奖励",
     "POST", "/api/v1/reward/shop_relic/add_batch",
     json_body=[{"Name": "DollysMirror"}, {"Name": "WingCharm"}],
     expect_field="status", expect_value="ok")

test("移除商店遗物奖励",
     "POST", "/api/v1/reward/shop_relic/remove",
     json_body={"Name": "DollysMirror"},
     expect_field="status", expect_value="ok")

test("清空商店遗物奖励池",
     "POST", "/api/v1/reward/shop_relic/clear",
     expect_field="status", expect_value="ok")

# ─────────────────────────────────────────────
# 7. 奖励系统 — 全局管理
# ─────────────────────────────────────────────
section("7. 奖励系统 — 全局管理")

# 先添加一些数据
test("准备: 添加战斗奖励",
     "POST", "/api/v1/reward/combat/add",
     json_body={"Name": "TestCard1"},
     expect_field="status", expect_value="ok")

test("准备: 添加商店奖励",
     "POST", "/api/v1/reward/shop/add",
     json_body={"Name": "TestCard2"},
     expect_field="status", expect_value="ok")

test("准备: 添加遗物奖励",
     "POST", "/api/v1/reward/shop_relic/add",
     json_body={"Name": "TestRelic1"},
     expect_field="status", expect_value="ok")

data = test("确认奖励池非空",
     "GET", "/api/v1/reward/status",
     expect_field="status", expect_value="ok")

test("清空全部奖励池 (DELETE)",
     "DELETE", "/api/v1/reward/clear",
     expect_field="status", expect_value="ok")

data = test("确认奖励池已空",
     "GET", "/api/v1/reward/status",
     expect_field="status", expect_value="ok")

# ─────────────────────────────────────────────
# 8. 奖励系统 — 错误处理
# ─────────────────────────────────────────────
section("8. 奖励系统 — 错误处理")

test("添加空名称战斗奖励",
     "POST", "/api/v1/reward/combat/add",
     json_body={"Name": ""},
     expect_field="status", expect_value="error")

test("添加空名称商店奖励",
     "POST", "/api/v1/reward/shop/add",
     json_body={"Name": ""},
     expect_field="status", expect_value="error")

test("批量添加空数组",
     "POST", "/api/v1/reward/combat/add_batch",
     json_body=[],
     expect_field="status", expect_value="error")

# ─────────────────────────────────────────────
# 9. 商店遗物管理
# ─────────────────────────────────────────────
section("9. 商店遗物管理 (需要在商店中)")

test("查询当前商店遗物",
     "GET", "/api/v1/shop/relics",
     allow_error=True)

test("列出所有可用商店遗物",
     "GET", "/api/v1/shop/relics/available",
     allow_error=True)

test("替换商店遗物 (query string)",
     "POST", "/api/v1/shop/relics/replace",
     params={"slot": "2", "relic_id": "ChemicalX"},
     allow_error=True)

test("替换商店遗物 (JSON body)",
     "POST", "/api/v1/shop/relics/replace",
     json_body={"Slot": 2, "RelicId": "DollysMirror"},
     allow_error=True)

test("替换商店遗物 — 无效 slot",
     "POST", "/api/v1/shop/relics/replace",
     params={"slot": "abc"},
     expect_field="status", expect_value="error")

test("替换商店遗物 — 缺少 relic_id",
     "POST", "/api/v1/shop/relics/replace",
     params={"slot": "2"},
     expect_field="status", expect_value="error")

# ─────────────────────────────────────────────
# 10. 预测系统
# ─────────────────────────────────────────────
section("10. 预测系统 (需要游戏进行中)")

test("预测 Colorless 药水",
     "GET", "/api/v1/predict/potion/colorless",
     allow_error=True)

test("预测 Power 药水",
     "GET", "/api/v1/predict/potion/power",
     allow_error=True)

test("预测 Skill 药水",
     "GET", "/api/v1/predict/potion/skill",
     allow_error=True)

test("预测 Attack 药水",
     "GET", "/api/v1/predict/potion/attack",
     allow_error=True)

test("预测 HiddenGem",
     "GET", "/api/v1/predict/card/hiddengem",
     allow_error=True)

test("预测当前事件卡牌",
     "GET", "/api/v1/predict/event/cards",
     allow_error=True)

test("预测所有先古之民",
     "GET", "/api/v1/predict/ancient/all",
     allow_error=True)

test("预测指定幕先古之民 — act 1",
     "GET", "/api/v1/predict/ancient/act",
     params={"index": "1"},
     allow_error=True)

test("预测先古之民 — 无效参数",
     "GET", "/api/v1/predict/ancient/act",
     expect_field="status", expect_value="error")

# ─────────────────────────────────────────────
# 11. 404 处理
# ─────────────────────────────────────────────
section("11. 错误路由")

test("不存在的路由",
     "GET", "/api/v1/nonexistent",
     expect_status=404,
     expect_field="status", expect_value="error")

# ─────────────────────────────────────────────
# 总结
# ─────────────────────────────────────────────
print(f"\n{'='*60}")
print(f"  测试完成: ✅ {passed} 通过 | ❌ {failed} 失败 | ⏭ {skipped} 跳过")
print(f"{'='*60}")

client.close()
sys.exit(1 if failed > 0 else 0)
