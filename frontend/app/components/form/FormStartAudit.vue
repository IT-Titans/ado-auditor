<script setup lang="ts">
import type { FormSubmitEvent } from "@nuxt/ui";
import * as v from "valibot";
import type {NuxtError} from "#app";

const loginSchema = v.object({
  organization: v.pipe(
    v.string(),
    // A name copied from a URL or a document often comes with a space around it.
    v.trim(),
    v.nonEmpty("Organization Name is required."),
    v.regex(ORGANIZATION_NAME_PATTERN, ORGANIZATION_NAME_MESSAGE)
  ),
  pat: v.pipe(v.string(), v.nonEmpty("Personal Access Token is required.")),
  email: v.pipe(v.string(), v.email("Email Address has a wrong format."),
      v.maxLength(
          300,
          "Your email has a wrong format. Please add a valid email address."
      ),
      v.nonEmpty("Email Address is required.")),
  acceptedDataPolicy: v.pipe(
    v.boolean(),
    v.literal(true, "You have to accept the data policy to make an audit.")
  ),
  // Optional for the user, but it has to be part of the schema: UForm submits what the
  // schema returns, and the backend requires the field.
  acceptedAnonymousAuditLogging: v.boolean(),
});

type LoginSchema = v.InferOutput<typeof loginSchema>;

const state = reactive({
  organization: "",
  pat: "",
  email: "",
  acceptedDataPolicy: false,
  acceptedAnonymousAuditLogging: false,
});

const loading = ref(false);
const isError = ref(false);
const error = ref<NuxtError | undefined>(undefined);

// The backend starts its answer to an incomplete answer of Azure DevOps with this text,
// and the server route passes it on as the data of the error.
function isIncompleteAnswer(body: unknown): boolean {
  const text = typeof body === "string" ? body : (body as { data?: unknown } | null | undefined)?.data;

  return typeof text === "string" && text.startsWith("Azure DevOps answered with incomplete data");
}

async function onSubmit(event: FormSubmitEvent<LoginSchema>) {
  loading.value = true;
  isError.value = false;

  try {
    const res = await $fetch("/api/audit", {
      method: "POST",
      body: JSON.stringify(event.data),
      headers: {
        "Content-Type": "application/json",
      },
      onResponseError: ({ response }) => {
        if (response.status === 401) {
          throw createError({
            statusCode: 401,
            statusMessage: "Invalid Organization Name or PAT."
          })
        } else if (response.status === 504) {
          throw createError({
            statusCode: 504,
            statusMessage: "Azure DevOps did not answer in time. Please start the audit again.",
          });
        } else if (response.status === 502 && isIncompleteAnswer(response._data)) {
          // Azure DevOps answered, but an entry lacked a member the audit cannot do without.
          // The backend names the member in its log, the user cannot act on it. A 502 of a
          // gateway on the way says nothing about Azure DevOps and keeps the generic message.
          throw createError({
            statusCode: 502,
            statusMessage: "Azure DevOps answered with incomplete data, so the audit could not be completed. Please start the audit again, and let us know through the contact page if this happens again.",
          });
        } else if (response.status === 503 && response.headers.get("retry-after")) {
          // The backend answers 503 with Retry-After when Azure DevOps kept throttling the
          // audit. A 503 without the header comes from somewhere else and keeps the
          // generic message.
          const seconds = Number(response.headers.get("retry-after"));
          const wait = Number.isFinite(seconds) && seconds > 0 ? `${Math.ceil(seconds)} seconds` : "a minute";
          throw createError({
            statusCode: 503,
            statusMessage: `Azure DevOps is limiting the requests for this organization at the moment. Please try again in ${wait}.`,
          });
        } else if (response.status === 500) {
          throw createError({
            statusCode: response.status,
            statusMessage: getErrorMessage(500),
            data: response._data,
          });
        } else {
          throw createError({
            statusCode: response.status,
            statusMessage: "An unknown error has occurred.",
            data: response._data,
          });
        }
    },
    });

    navigateTo(`/audit/${res.data.id}`);
  } catch (err) {
    isError.value = true;
    loading.value = false;
    // A request without an answer is no NuxtError. Without a message of its own the alert
    // would stay hidden, or show the error of an earlier attempt.
    error.value = isNuxtError(err)
      ? err
      : createError({
          statusCode: 500,
          statusMessage: "The service did not answer. Please check your connection and start the audit again.",
        });
    return;
  }
}
</script>

<template>
  <div class="flex flex-col items-center gap-4 w-full">
    <UAlert v-if="isError && error" icon="tabler:alert-octagon" color="error" variant="soft" title="Something went wrong!">
      <template #description>
        <span v-if="error.statusCode === 401">
          {{ error.statusMessage }} For more information how to generate an PAT, go to
          <ULink to="/docs/pat-generation" class="text-inherit font-bold">PAT Generation documentation</ULink>.
        </span>
        <span v-else>
          {{error.statusMessage}}
        </span>
      </template>
    </UAlert>
    <ClientOnly>
    <UForm :schema="loginSchema" :state class="grid grid-cols-1 md:grid-cols-2 gap-6 w-5/6"  @submit="onSubmit">
      <UFormField name="organization" required size="xl" help="Letters A-Z, digits and hyphens, for example contoso-dev.">
        <template #label>
          Organization Name
          <UTooltip text="The organization name is the unique identifier for your Azure DevOps Instance">
            <UIcon name="i-lucide-circle-question-mark" class="size-6" />
          </UTooltip>
        </template>
        <UInput v-model="state.organization" placeholder="Contoso" class="w-full"/>
      </UFormField>
      <UFormField name="pat" required size="xl">
        <template #label>
          Personal Access Token
          <UTooltip text="The Personal Access Token (PAT) is a secure way to authenticate and authorize access to your Azure DevOps resources.">
            <UIcon name="i-lucide-circle-question-mark" class="size-6" />
          </UTooltip>
        </template>
        <template #hint>
          <ULink to="/docs/pat-generation">Need Help?</ULink>
        </template>
        <UInput v-model="state.pat" type="password" placeholder="45faksjd59d65as6yd5cs5g9s" class="w-full" />
      </UFormField>
      <UFormField name="email" required size="xl" class="w-full md:col-span-2">
        <template #label>
          Email Address
        </template>
        <UInput v-model="state.email" placeholder="info@contoso.com" class="w-full" />
      </UFormField>
      <UFormField name="acceptedDataPolicy" size="xl" class="md:col-span-2">
        <UCheckbox v-model="state.acceptedDataPolicy" size="xl" name="acceptedDataPolicy">
          <template #label>
            I accept the
            <ULink target="_blank" href="/privacy-policy" class="text-blue-500" >data policy</ULink>
            <span class="text-red-500"> *</span>
          </template>
        </UCheckbox>
      </UFormField>
      <UFormField name="acceptedAnonymousAuditLogging" size="xl" class="md:col-span-2">
        <UCheckbox v-model="state.acceptedAnonymousAuditLogging" size="xl" name="acceptedAnonymousAuditLogging">
          <template #label>
            <p>
              Allow
              <UModal
                title="Anonymous data collection"
                :close="{
                  color: 'primary',
                  variant: 'ghost',
                }"
              >
                <span
                    class="focus-visible:outline-primary hover:text-default cursor-pointer transition-colors text-blue-500"
                    @click.prevent>
                  anonymous data collection
                </span>
                <template #body>
                  <LegalsAnonymousLogging />
                </template>
              </UModal>
            </p>
          </template>
        </UCheckbox>
      </UFormField>
      <UButton class="w-full py-3 px-6 md:col-span-2 text-center inline-block" type="submit" label="Submit" :disabled="loading" :loading="loading" />
      <div v-if="loading" class="fixed inset-0 bg-black/50 z-50 flex items-center justify-center">
        <div class="bg-white p-8 rounded shadow-md flex flex-col items-center">
          <UIcon name="tabler:loader-2" class="animate-spin mb-4" />
          <p>Creating your organization audit.</p>
          <p>Please wait while we create your audit. This may take a few minutes.</p>
          <p>As soon as the audit has been successfully created, you will be automatically forwarded to it.</p>
        </div>
      </div>
    </UForm>
      <template #fallback>
        <!-- Same footprint as the form, but nothing a browser could submit. The form only exists
             once the page runs in the browser, so no PAT can leave it as a query string before then. -->
        <div class="grid grid-cols-1 md:grid-cols-2 gap-6 w-5/6" aria-hidden="true">
        <div class="h-[68px]">
          <USkeleton class="h-5 w-40 mb-1" />
          <USkeleton class="h-10 w-full" />
        </div>
        <div class="h-[68px]">
          <USkeleton class="h-5 w-40 mb-1" />
          <USkeleton class="h-10 w-full" />
        </div>
        <div class="md:col-span-2 h-[68px]">
          <USkeleton class="h-5 w-40 mb-1" />
          <USkeleton class="h-10 w-full" />
        </div>
        <USkeleton class="md:col-span-2 h-6 w-72" />
        <USkeleton class="md:col-span-2 h-6 w-72" />
        <USkeleton class="md:col-span-2 h-11 w-full" />
      </div>
    </template>
    </ClientOnly>
  </div>
</template>

<style scoped></style>
