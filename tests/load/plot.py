import csv
import glob
import os
import matplotlib.pyplot as plt

RUNS = [
    ("base", "results/base_stats.csv", 1),
    ("load", "results/load_stats.csv", 50),
    ("stress100", "results/stress100_stats.csv", 100),
    ("stress200", "results/stress200_stats.csv", 200),
    ("stress300", "results/stress300_stats.csv", 300),
]

users, p95, err = [], [], []

for name, path, u in RUNS:
    if not os.path.exists(path):
        print(f"skip {name}: {path} not found")
        continue
    with open(path, newline="", encoding="utf-8") as f:
        rows = list(csv.DictReader(f))
    agg = next((r for r in rows if r.get("Name") == "Aggregated"), None)
    if agg is None:
        print(f"skip {name}: no Aggregated row")
        continue

    req = float(agg.get("Request Count", 0) or 0)
    fail = float(agg.get("Failure Count", 0) or 0)
    p95_val = float(agg.get("95%", 0) or 0)
    err_pct = (fail / req * 100.0) if req > 0 else 0.0

    users.append(u)
    p95.append(p95_val)
    err.append(err_pct)
    print(f"{name}: users={u}, p95={p95_val}, errors={err_pct:.2f}%")

if len(users) < 2:
    raise SystemExit("Недостаточно данных для графика: нужно ≥2 прогона с Aggregated.")

fig, ax1 = plt.subplots(figsize=(8, 5))
ax1.plot(users, p95, marker="o", color="tab:blue")
ax1.set_xlabel("Пользователи")
ax1.set_ylabel("p95, мс", color="tab:blue")
ax1.grid(True)
ax1.set_xticks(users)

ax2 = ax1.twinx()
ax2.plot(users, err, marker="s", color="tab:red")
ax2.set_ylabel("Ошибки, %", color="tab:red")

plt.title("p95 и ошибки vs пользователи")
fig.tight_layout()
plt.savefig("load_plots/p95_vs_users.png", dpi=150)
print("saved load_plots/p95_vs_users.png")