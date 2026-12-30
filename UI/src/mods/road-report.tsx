import classNames from "classnames";
import { useValue } from "cs2/api";
import { FOCUS_DISABLED } from "cs2/input";
import { Button, Panel, Portal, Scrollable } from "cs2/ui";
import { ReactNode, useState } from "react";
import { DestinationKind, readRoad, RoadDestination, RoadExit, RoadReport, roadReport$ } from "bindings";
import { DecisionLabel, Strings, useStrings } from "locale";
import { Action } from "./action";
import styles from "./sign-panel.module.scss";

const MAX_TARGETS = 5;
const MAX_TARGETS_PER_KIND = 2;

interface PartProps {
    strings: Strings;
}

const Tag = ({ children, strong }: { children: ReactNode; strong?: boolean }) => (
    <div className={classNames(styles.roadTag, strong && styles.strongTag)}>{children}</div>
);

/** Ad satırı daraltır; oyuncunun verdiği ad küçük bir etiketle ayrılır. */
const RoadName = ({ name, isCustom, strings }: PartProps & { name: string; isCustom: boolean }) => (
    <>
        <div className={classNames(styles.roadName, !name && styles.unnamed)}>{name || strings.unnamedRoad}</div>
        {name && isCustom && <Tag>{strings.customName}</Tag>}
    </>
);

const getDecision = (report: RoadReport): DecisionLabel => {
    if (report.isWrongWay) return "WrongWay";
    if (report.isClosedLoop) return "ClosedLoop";
    if (report.decision === "Diverge" && report.exits.some((exit) => exit.role === "Fork")) return "Fork";
    if (report.decision === "Diverge" && report.exits.some((exit) => exit.role === "Mainline")) return "HighwayExit";
    return report.decision;
};

/** Sıra C# tarafının önceliğidir; tek bir tür listeyi doldurmasın diye her türden en çok ikisi gösterilir. */
const pickTargets = (exit: RoadExit) => {
    const counts: Partial<Record<DestinationKind, number>> = {};
    return exit.destinations
        .filter(({ kind, name }) => !(kind === "NamedRoad" && name === exit.roadName))
        .filter(({ kind }) => (counts[kind] = (counts[kind] ?? 0) + 1) <= MAX_TARGETS_PER_KIND)
        .slice(0, MAX_TARGETS);
};

const Target = ({ target, strings }: PartProps & { target: RoadDestination }) => (
    <div className={styles.roadRow}>
        <div className={styles.roadKind}>{strings.destinationKinds[target.kind]}</div>
        <RoadName name={target.name} isCustom={target.isCustomName} strings={strings} />
        {!target.isShortest && <Tag>{strings.detour}</Tag>}
        <div className={styles.roadDistance}>
            {target.length > 0 ? strings.structureRange(target.distance, target.length) : strings.wholeMetres(target.distance)}
        </div>
    </div>
);

const CurrentRoad = ({ report, strings }: PartProps & { report: RoadReport }) => {
    const layout = report.opposingLanes === 0 ? strings.oneWay : report.isDivided ? strings.dividedRoad : strings.twoWay;
    const facts = [
        report.isHighway ? strings.highwayRoad : strings.urbanRoad,
        layout,
        strings.laneTotal(report.lanes, report.opposingLanes),
        report.speedLimit > 0 && strings.speedLimit(report.speedLimit),
    ];

    return (
        <div className={styles.roadSection}>
            <div className={styles.roadRow}>
                <div className={styles.currentRoad}>
                    <RoadName name={report.roadName} isCustom={report.isCustomName} strings={strings} />
                </div>
                {/* Tek yönlü yolun karşı yönü yoktur. */}
                <Action
                    className={styles.flipAction}
                    label={strings.flipDirection}
                    disabled={report.opposingLanes === 0}
                    onSelect={() => readRoad("Flip")}
                />
            </div>
            <div className={styles.roadFacts}>{facts.filter(Boolean).join(" • ")}</div>
            <div className={styles.roadFacts}>
                {report.district ? strings.district(report.district, report.oppositeDistrict) : strings.noDistrict}
            </div>
        </div>
    );
};

const Decision = ({ report, strings }: PartProps & { report: RoadReport }) => {
    const decision = getDecision(report);
    const distance = decision === "None" ? strings.withinDistance(report.decisionDistance) : strings.wholeMetres(report.decisionDistance);

    return (
        <div className={styles.roadSection}>
            <div className={styles.label}>{strings.firstDecision}</div>
            <div className={styles.roadRow}>
                <div className={styles.decision}>{strings.decisions[decision]}</div>
                {report.isNearJunction && <Tag strong>{strings.nearJunction}</Tag>}
                {report.isInsideRoundabout && <Tag strong>{strings.insideRoundabout}</Tag>}
                {decision !== "WrongWay" && <div className={styles.roadDistance}>{distance}</div>}
            </div>
        </div>
    );
};

const Exit = ({ exit, strings }: PartProps & { exit: RoadExit }) => (
    <div className={styles.roadExit}>
        <div className={styles.roadRow}>
            <div className={styles.direction}>{strings.directions[exit.direction]}</div>
            {exit.role !== "Ordinary" && <Tag strong>{strings.exitRoles[exit.role]}</Tag>}
            <RoadName name={exit.roadName} isCustom={exit.isCustomName} strings={strings} />
            <div className={styles.roadDistance}>{strings.wholeMetres(exit.distance)}</div>
        </div>
        {pickTargets(exit).map((target, i) => (
            <Target key={i} target={target} strings={strings} />
        ))}
    </div>
);

/** Son yol okumasının salt okunur özeti; ana panelin yanında ayrı durur, onun alanlarını kapatmaz. */
export const RoadReportCard = () => {
    const strings = useStrings();
    const report = useValue(roadReport$);
    const [collapsed, setCollapsed] = useState(false);

    if (!report) return null;

    return (
        <Portal>
            <Panel
                draggable
                initialPosition={{ x: 0.32, y: 0.06 }}
                className={styles.roadPanel}
                header={
                    <>
                        <div className={styles.title}>{strings.roadReport}</div>
                        {/* Başlık paneli sürükler ve odaklanabilen tek düğme taşır; o da kapatma düğmesidir. */}
                        <div className={styles.headerButton} onMouseDown={(e) => e.stopPropagation()}>
                            <Button
                                variant="flat"
                                focusKey={FOCUS_DISABLED}
                                className={styles.presetsButton}
                                onSelect={() => setCollapsed(!collapsed)}
                            >
                                {collapsed ? strings.expand : strings.collapse}
                            </Button>
                        </div>
                    </>
                }
                onClose={() => readRoad("Close")}
            >
                <div className={styles.content}>
                    {collapsed ? (
                        <Decision report={report} strings={strings} />
                    ) : (
                        <Scrollable vertical trackVisibility="scrollable" className={styles.roadBody}>
                            <CurrentRoad report={report} strings={strings} />
                            <Decision report={report} strings={strings} />
                            {report.ahead.length > 0 && (
                                <div className={styles.roadSection}>
                                    <div className={styles.label}>{strings.beforeDecision}</div>
                                    {report.ahead.map((target, i) => (
                                        <Target key={i} target={target} strings={strings} />
                                    ))}
                                </div>
                            )}
                            {report.exits.length > 0 && (
                                <div className={styles.roadSection}>
                                    <div className={styles.label}>{strings.exits}</div>
                                    {report.exits.map((exit, i) => (
                                        <Exit key={i} exit={exit} strings={strings} />
                                    ))}
                                    {report.exits.some((exit) => exit.isTruncated) && (
                                        <div className={styles.hint}>{strings.truncatedSearch}</div>
                                    )}
                                </div>
                            )}
                        </Scrollable>
                    )}
                </div>
            </Panel>
        </Portal>
    );
};
