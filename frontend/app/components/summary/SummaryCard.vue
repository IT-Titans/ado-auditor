<script setup lang="ts">
import { navIcons } from "@/constants/navMeta";

const route = useRoute();

const props = defineProps<{
  scope: Scope;
  totalCount: number;
  criticalCount: number;
  warningCount: number;
  okCount: number;
  headerLink?: string;
  orientation?: "horizontal" | "vertical";
  ruleLinksInactive?: boolean;
}>();

const { isEnabled } = useFeatureFlags();

const counts = computed(() => ({
  critical: props.criticalCount,
  warning: props.warningCount,
  ok: props.okCount,
}));

const rings = computed(() => buildRings(counts.value, props.totalCount));

const linkTitle = computed(() => cardLinkTitle(props.scope));

const overViewLink = computed(() =>
  cardOverviewLink(props.headerLink, route.path, props.scope)
);

const display = computed(() => cardDisplay(counts.value, props.totalCount));

const statusText = computed(() => cardStatusText(counts.value, props.totalCount));

// TODO: If Project Rules and Groups Rules implemented remove this stuff.
// Note: for demo usage ( e.g. on landing page ) we need to deactivate links, so keep this.
const disabledLink = computed(() =>
  cardLinksDisabled(props.scope, props.ruleLinksInactive)
);

const iconComponent = computed(() => navIcons[props.scope]);

const comingSoonBadgeShown = computed(() =>
  showComingSoonBadge(props.scope, isEnabled)
);
</script>

<template>
  <UCard>
    <template #header>
      <div class="flex justify-between">
        <ULink
          :to="overViewLink"
          inactive-class="no-underline hover:text-primary!"
          class="flex items-center gap-2"
          :disabled="disabledLink"
        >
          <component :is="iconComponent" v-if="iconComponent" class="size-5" />
          {{ linkTitle }}
        </ULink>
        <ComingSoonBadge v-show="comingSoonBadgeShown" status="Coming Soon" />
      </div>
    </template>
    <div class="flex flex-col space-y-4">
      <div
        :class="[
          'flex flex-col gap-6 md:flex-row md:gap-4 w-full',
        ]"
      >
        <ChartRadialBar :rings class="self-center">
          <template #center>
            <span :class="['text-xl font-semibold', display.class]">{{
              display.text
            }}</span>
          </template>
        </ChartRadialBar>
        <div class="flex flex-col w-full">
          <p class="mb-4">
            Status: <span>{{ statusText }}</span>
          </p>
          <div class="flex gap-3 flex-col ml-2">
            <ULink
              :to="ruleSeverityLink(route.params.id, scope, 'critical')"
              class="flex items-center gap-2"
              :disabled="disabledLink"
            >
              <StatCircle :color="criticalCount > 0 ? 'critical' : 'default'">
                <span class="font-semibold">{{ criticalCount }}</span>
              </StatCircle>
              <p :class="!disabledLink && 'hover:underline'">
                {{ linkTitle }} with critical issues
              </p>
            </ULink>
            <ULink
              :to="ruleSeverityLink(route.params.id, scope, 'warning')"
              class="flex items-center gap-2"
              :disabled="disabledLink"
            >
              <StatCircle :color="warningCount > 0 ? 'warning' : 'default'">
                <span class="font-semibold">{{ warningCount }}</span>
              </StatCircle>
              <p :class="!disabledLink && 'hover:underline'">
                {{ linkTitle }} with warning
              </p>
            </ULink>
            <ULink
              :to="ruleSeverityLink(route.params.id, scope, 'ok')"
              class="flex items-center gap-2"
              :disabled="disabledLink"
            >
              <StatCircle :color="okCount > 0 ? 'ok' : 'default'">
                <span class="font-semibold">{{ okCount }}</span>
              </StatCircle>
              <p :class="!disabledLink && 'hover:underline'">
                {{ linkTitle }} are ok
              </p>
            </ULink>
          </div>
        </div>
      </div>
    </div>
  </UCard>
</template>
