<script setup lang="ts">
definePageMeta({
  layout: "audit-default",
  middleware: ['check-audit-id']
});

const router = useRouter();
const route = useRoute();
const { isEnabled } = useFeatureFlags();

const fetchUrl = computed(() => `/api/audit/${route.params.id}`);
const { data, error } = await useAsyncData<AuditData>(
  `audit-data-${route.params.id}`,
  () => {
    return $fetch<AuditData>(fetchUrl.value, {
      timeout: 1000 * 60 * 10,
    });
  },
  {
    transform: (input) => ({
      ...input,
      summaries: withDisabledScopes(input.summaries, isEnabled),
    }),
  }
);

if (error.value) {
  console.error("Error fetching audit data: ", error.value);
  if (error.value.statusCode === 410) {
    router.replace(linkTemplates.global.expiredAudit());
  }
}
</script>

<template>
  <DataFetchWrapper :error="error">
    <UContainer class="flex flex-1 flex-col py-4 gap-4">
      <SummaryContainer :audit-categories="data?.summaries ?? []" />
      <AuditValidTimer
        :requested-at="data?.requestedAt ?? ''"
        :valid-until="data?.validUntil ?? ''"
        :organization-name="data?.organizationName ?? ''"
      />
    </UContainer>
  </DataFetchWrapper>
</template>

<style scoped></style>
