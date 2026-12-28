#pragma once

// Product identity + compatibility pins (AGENT.md §11.2, §16: vSRO 1.188 is the target
// baseline; every release must pin the exact supported sro_client.exe build hash — the
// hash is recorded in the release compatibility matrix once a build exists, see blocker
// B-1 in Documentation/Engineering/REPOSITORY_AUDIT.md).

#define KITO_PRODUCT_NAME        L"KitoFilter"
#define KITO_PRODUCT_VERSION     L"0.1.0-alpha1"
#define KITO_TARGET_VSRO         L"1.188"

// Contract families this DLL exchanges with the filter backend (payload schemas live in
// platform/src/Platform.Contracts/RegistryAndCommandContracts.cs — wire format must be
// versioned together; see docs/architecture/PRODUCTDLL_REGISTRATION_NOTES.md §5).
#define KITO_CONTRACT_FEATURE_REGISTRY "feature-registry-v1"
#define KITO_CONTRACT_PANEL_COMMAND    "panel-command-v1"
#define KITO_CONTRACT_AUDIT_EVENT      "audit-event-v1"
