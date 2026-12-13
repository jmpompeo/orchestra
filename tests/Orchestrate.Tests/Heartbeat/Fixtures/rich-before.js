window.ORCHESTRA_HEARTBEAT = {
  "Version": 1,
  "runId": "rich-run",
  "createdAt": "2099-01-01T00:00:00Z",
  "startedAt": "2099-01-01T00:00:00.1234567+00:00",
  "totalTasks": "5",
  "timeBudgetMinutes": 90,
  "staleAfterSeconds": 600,
  "tokenBudget": 1000000,
  "tokensUsed": 4200,
  "usageSource": "claude-otel",
  "usageUpdatedAt": "2099-01-01T00:10:00Z",
  "usageTotals": { "zeta": 5, "alpha": 7, "Mid": 1 },
  "usageSampleIds": ["s:1", "s:2"],
  "usageSeriesTotals": { "b:2": 10, "a:1": 20 },
  "boundSessionId": "bound-é-session",
  "lastProbeAt": "2099-01-01T00:01:00Z",
  "lastProbeSessionId": "probe",
  "lastHookAt": "2099-01-01T00:02:00Z",
  "hookState": "active",
  "events": [
    {"task": "T1", "status": "started", "reason": "go </script><script>alert('x')</script> & \"quoted\" \u00e9 \u2028 😀", "at": "2099-01-01T00:00:00.5Z"},
    {"task": "T1", "status": "failed", "reason": "same", "at": "2099-01-01T00:00:01Z"},
    {"task": "T1", "status": "failed", "reason": "same", "at": "2099-01-01T00:00:02Z"},
    {"task": "T2", "status": "blocked", "reason": "decision-D1: keep the route?", "at": "2099-01-01T00:00:03Z"},
    {"task": "T3", "status": "finished", "reason": "done", "at": "2099-01-01T00:00:04Z"},
    {"task": "T10", "status": "blocked", "reason": "b", "at": "2099-01-01T00:00:05Z"}
  ],
  "snapshot": {
    "outcome": "Rich <outcome> & more",
    "phase": "awaiting-input",
    "current": "Waiting",
    "next": "Decide",
    "changes": ["one", "two \u00e9"],
    "tasks": [
      {"id": "T1", "name": "First", "state": "in-progress", "evidence": "ev"},
      {"id": "T2", "name": "Second", "state": "pending", "evidence": ""}
    ],
    "action": {"needed": "Choose scope", "blocks": "Implementation"},
    "implementation": "in-progress",
    "validation": "pending",
    "outcomeStatus": "unverified",
    "outcomeEvidence": "",
    "source": "kickoff:progress.md",
    "updatedAt": "2099-01-01T00:05:00Z"
  },
  "dashboardHash": "ABCDEF0123456789"
};