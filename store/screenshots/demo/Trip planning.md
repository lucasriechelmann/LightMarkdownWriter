---
title: Weekend trip to the coast
tags: [travel, plans]
---

# Weekend trip to the coast

A short plan for **two days** by the sea, written in *markdown* and shared as a PDF.

> [!TIP]
> Book the ferry early: Saturday morning sailings sell out by Thursday.

## Schedule

| Day      | Morning         | Afternoon           | Evening          |
|----------|-----------------|---------------------|------------------|
| Saturday | Ferry at 08:30  | Cliff walk (6 km)   | Fish market      |
| Sunday   | Lighthouse tour | Beach and swimming  | Train home 19:10 |

## Packing list

- [x] Tickets and booking codes
- [x] Rain jacket
- [ ] Sun cream
- [ ] Camera and charger

## Budget

The total cost is $\sum_{i=1}^{n} c_i \approx 240$ per person, where $c_i$ is each item below.

$$
\text{per person} = \frac{\text{ferry} + \text{hotel} + \text{food}}{2}
$$

## Route

```mermaid
flowchart LR
    A[Home] -->|Train| B(Harbour)
    B -->|Ferry| C{Island}
    C --> D[Cliff walk]
    C --> E[Lighthouse]
    D --> F[Fish market]
```

## Split the bill

```js
const split = (total, people) => (total / people).toFixed(2);
console.log(split(480, 2)); // "240.00"
```

> [!NOTE]
> The tide is lowest at 15:20 on Saturday, the best time for the rock pools. :ocean:

Footnotes work too.[^1]

[^1]: Ferry times change in winter, so check the timetable again the week before.
