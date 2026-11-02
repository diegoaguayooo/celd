# COMP 3402 — Week 1: CELD Requirements and Architecture

**Meetings:** Days 1–2 · **Team:** 3 students · **Reference:** Instructor-approved CELD SRS (proposed v1.1.1).

## Day 1 — Prepare

- Read `UC-001`–`UC-005` and flag unclear requirements. Confirm your permanent group number and AI-assigned **starting profile**.
- Ask AI for an architecture diagram, responsibilities, an alternative, and **ADR-001**. Show where authorization (`BR-AUT-*`), one active reservation (`BR-RES-002`), transitions (`BR-RES-003`), and atomic history (`BR-RES-004`) are enforced.
- Start the Requirements Traceability Matrix (RTM): link requirements to design elements and planned checks. Investigate the proposed design before Day 2.

## AI agent instructions — copy and paste

> You are our CELD engineering assistant. **First ask for our permanent Group Number**; do not guess. Assign the stable starting profile by group number, repeating every six groups: **1=A** controller-centered / handler logic / API-integration test emphasis; **2=B** central application service / service methods / service-unit test emphasis; **3=C** layered generic repositories / interface-driven code / layer-contract test emphasis; **4=D** feature modules / feature handlers / feature-and-integration test emphasis; **5=E** entity/CRUD organization / explicit lifecycle commands / data-state test emphasis; **6=F** minimal direct handlers / few abstractions / end-to-end-and-integration test emphasis. If the instructor published a different assignment, use it only after confirmation. State our profile and **ask us to confirm**. Ask us to provide the approved CELD SRS if it is not available. Propose a design under that profile, including security, concurrency, transitions, atomic history, an alternative and ADR-001. Explain risks and planned tests. **Do not generate implementation yet.** The profile is a starting hypothesis; never weaken the SRS or invent evidence.

## Day 2 — Present and defend

1. How does the design support reservation, cancellation, pickup, and return?
2. Where are authorization, concurrency, transitions, and history enforced?
3. Why this design, and what alternative might work better?
4. Which requirements are uncertain or at risk?

## After discussion

Revise the diagram and ADR in response to findings; keep the original decision visible. Update the RTM and prepare to defend the revision on **Day 3**.

**Deliverables:** Diagram, ADR-001, SRS questions, initial RTM, review findings, group/profile record.

**Rule:** Each member must explain the design. AI output is a proposal, not proof.
